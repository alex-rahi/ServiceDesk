using System.Diagnostics;
using System.Net;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Api;

public sealed class InfrastructureHealthService(
    AppDbContext database,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    TimeProvider time,
    ProcessStart processStart)
{
    public async Task<InfrastructureStatusDto> GetAsync(CancellationToken cancellationToken)
    {
        var checkedAt = time.GetUtcNow().UtcDateTime;
        var elapsed = Stopwatch.StartNew();
        var databaseStatus = await CheckDatabaseAsync(cancellationToken);
        var workerStatus = await CheckWorkerAsync(checkedAt, cancellationToken);
        var portalStatus = await CheckProbeAsync(
            "IIS portal",
            configuration["Health:PortalProbeUrl"],
            "Set Health:PortalProbeUrl to the IIS site health address.",
            cancellationToken);
        var deploymentStatus = CheckDeployment();
        var onOpenShift = configuration.GetValue("ServiceDesk:RunningOnOpenShift", false);
        elapsed.Stop();
        var apiName = onOpenShift ? "OpenShift API" : "API process";
        var uptime = checkedAt - processStart.StartedUtc;
        var components = new List<ComponentStatusDto>
        {
            new(apiName, "Healthy", $"Process has been running for {uptime:hh\\:mm\\:ss}.", (int)elapsed.ElapsedMilliseconds, false),
            databaseStatus,
            workerStatus,
            portalStatus,
            deploymentStatus
        };

        if (!onOpenShift)
        {
            components.Add(await CheckProbeAsync(
                "OpenShift API",
                configuration["Health:OpenShiftProbeUrl"],
                "Set Health:OpenShiftProbeUrl to the OpenShift route health address.",
                cancellationToken));
        }

        var incidents = await ReadIncidentsAsync(checkedAt, cancellationToken);
        return new InfrastructureStatusDto(
            configuration["ServiceDesk:EnvironmentName"] ?? "Local",
            "Measured",
            checkedAt,
            components,
            incidents);
    }

    private async Task<ComponentStatusDto> CheckDatabaseAsync(CancellationToken cancellationToken)
    {
        var elapsed = Stopwatch.StartNew();
        try
        {
            var connection = database.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            command.CommandTimeout = 5;
            var result = await command.ExecuteScalarAsync(cancellationToken);
            elapsed.Stop();
            if (result is null)
            {
                return new ComponentStatusDto("Database", "Unhealthy", "The database did not return a result.", (int)elapsed.ElapsedMilliseconds, false);
            }

            var provider = database.Database.ProviderName ?? "database";
            return new ComponentStatusDto(
                "Database",
                "Healthy",
                $"SELECT 1 succeeded through {provider}.",
                (int)elapsed.ElapsedMilliseconds,
                false);
        }
        catch (Exception exception)
        {
            elapsed.Stop();
            return new ComponentStatusDto("Database", "Unhealthy", Safe(exception), (int)elapsed.ElapsedMilliseconds, false);
        }
    }

    private async Task<ComponentStatusDto> CheckWorkerAsync(DateTime checkedAt, CancellationToken cancellationToken)
    {
        try
        {
            var beat = await database.Heartbeats
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.WorkerName == OverdueProcessor.WorkerName, cancellationToken);
            if (beat is null)
            {
                return new ComponentStatusDto(
                    "Windows Service",
                    "NotReported",
                    "No heartbeat has been written. The worker is stopped or cannot reach the database.",
                    null,
                    false);
            }

            var staleAfter = Math.Clamp(configuration.GetValue("Health:WorkerStaleAfterSeconds", 180), 30, 3600);
            var age = checkedAt - beat.SeenAtUtc;
            if (age > TimeSpan.FromSeconds(staleAfter))
            {
                return new ComponentStatusDto(
                    "Windows Service",
                    "Unhealthy",
                    $"Last heartbeat was {Math.Round(age.TotalSeconds)} seconds ago.",
                    null,
                    false);
            }

            var status = beat.Status == "Running" ? "Healthy" : "Degraded";
            return new ComponentStatusDto(
                "Windows Service",
                status,
                $"Heartbeat {beat.Status}. Last overdue pass logged {beat.OverdueProcessed} notification(s).",
                null,
                false);
        }
        catch (Exception exception)
        {
            return new ComponentStatusDto("Windows Service", "Unhealthy", Safe(exception), null, false);
        }
    }

    private async Task<ComponentStatusDto> CheckProbeAsync(
        string name,
        string? url,
        string missingDetail,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return new ComponentStatusDto(name, "NotConfigured", missingDetail, null, false);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return new ComponentStatusDto(name, "NotConfigured", "The probe address must be an absolute http or https URL.", null, false);
        }

        var elapsed = Stopwatch.StartNew();
        try
        {
            var client = httpClientFactory.CreateClient("probes");
            using var response = await client.GetAsync(uri, cancellationToken);
            elapsed.Stop();
            var reachable = response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent || (int)response.StatusCode is 302 or 401;
            var status = reachable ? "Healthy" : "Unhealthy";
            return new ComponentStatusDto(
                name,
                status,
                $"Probe returned HTTP {(int)response.StatusCode}.",
                (int)elapsed.ElapsedMilliseconds,
                false);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            elapsed.Stop();
            return new ComponentStatusDto(name, "Unreachable", Safe(exception), (int)elapsed.ElapsedMilliseconds, false);
        }
    }

    private ComponentStatusDto CheckDeployment()
    {
        var revision = configuration["ServiceDesk:DeploymentRevision"];
        if (string.IsNullOrWhiteSpace(revision))
        {
            return new ComponentStatusDto(
                "Deployment",
                "NotReported",
                "Set ServiceDesk:DeploymentRevision to the build or image tag being served.",
                null,
                false);
        }

        return new ComponentStatusDto("Deployment", "Healthy", $"Revision {revision}.", null, false);
    }

    private async Task<IReadOnlyList<IncidentDto>> ReadIncidentsAsync(DateTime checkedAt, CancellationToken cancellationToken)
    {
        try
        {
            var overdue = await database.Tickets
                .AsNoTracking()
                .Where(ticket =>
                    ticket.DueAtUtc < checkedAt &&
                    ticket.Status != TicketStatus.Resolved &&
                    ticket.Status != TicketStatus.Closed)
                .OrderBy(ticket => ticket.DueAtUtc)
                .Take(8)
                .Select(ticket => new IncidentDto(
                    "Ticket SLA",
                    ticket.Priority.ToString(),
                    TicketNumbers.Format(ticket.Number) + " is past its response target.",
                    ticket.DueAtUtc,
                    false))
                .ToListAsync(cancellationToken);

            var notifications = await database.Notifications
                .AsNoTracking()
                .OrderByDescending(entry => entry.CreatedAtUtc)
                .Take(8)
                .Select(entry => new IncidentDto(
                    "Worker log",
                    "Info",
                    entry.Message,
                    entry.CreatedAtUtc,
                    false))
                .ToListAsync(cancellationToken);

            return overdue.Concat(notifications).OrderByDescending(item => item.OccurredAtUtc).Take(12).ToList();
        }
        catch (Exception exception)
        {
            return
            [
                new IncidentDto("Database", "Critical", Safe(exception), checkedAt, false)
            ];
        }
    }

    private static string Safe(Exception exception)
    {
        var message = exception.Message.Replace(Environment.NewLine, " ");
        var password = message.IndexOf("Password=", StringComparison.OrdinalIgnoreCase);
        if (password >= 0)
        {
            message = message[..password] + "Password=(redacted)";
        }

        return message.Length <= 300 ? message : message[..300];
    }
}

public sealed class ProcessStart
{
    public DateTime StartedUtc { get; } = DateTime.UtcNow;
}
