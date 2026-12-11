using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ServiceDesk.Domain;

namespace ServiceDesk.Data;

public sealed class OverdueProcessor(AppDbContext database, TimeProvider time, ILogger<OverdueProcessor> logger)
{
    public const string WorkerName = "ServiceDeskWorker";

    public async Task<int> ProcessAsync(CancellationToken cancellationToken)
    {
        var utcNow = time.GetUtcNow().UtcDateTime;
        var overdue = await database.Tickets
            .Include(ticket => ticket.Assignee)
            .Include(ticket => ticket.Requester)
            .Where(ticket =>
                !ticket.OverdueNotified &&
                ticket.DueAtUtc < utcNow &&
                ticket.Status != TicketStatus.Resolved &&
                ticket.Status != TicketStatus.Closed)
            .ToListAsync(cancellationToken);

        foreach (var ticket in overdue)
        {
            ticket.OverdueNotified = true;
            ticket.UpdatedAtUtc = utcNow;
            var assignee = ticket.Assignee?.DisplayName ?? "unassigned";
            var message =
                $"Ticket {TicketNumbers.Format(ticket.Number)} ({ticket.Priority}) is past its response target. " +
                $"Requester: {ticket.Requester.DisplayName}. Assignee: {assignee}.";
            database.Events.Add(new TicketEvent
            {
                Id = Guid.NewGuid(),
                TicketId = ticket.Id,
                Action = "Overdue detected",
                NewValue = ticket.Priority.ToString(),
                CreatedAtUtc = utcNow
            });
            if (ticket.Priority == TicketPriority.Critical)
            {
                database.Events.Add(new TicketEvent
                {
                    Id = Guid.NewGuid(),
                    TicketId = ticket.Id,
                    Action = "Escalated",
                    NewValue = "Critical ticket passed its response target",
                    CreatedAtUtc = utcNow
                });
            }

            database.Notifications.Add(new NotificationLog
            {
                Id = Guid.NewGuid(),
                TicketId = ticket.Id,
                Channel = "Log",
                Message = message.Length > 1000 ? message[..1000] : message,
                CreatedAtUtc = utcNow
            });
            logger.LogInformation(
                "Overdue notification logged for {Number}. Priority {Priority}. Assignee {Assignee}",
                TicketNumbers.Format(ticket.Number),
                ticket.Priority,
                assignee);
        }

        if (overdue.Count > 0)
        {
            await database.SaveChangesAsync(cancellationToken);
        }

        return overdue.Count;
    }

    public async Task RecordHeartbeatAsync(
        int overdueProcessed,
        string status,
        string? detail,
        CancellationToken cancellationToken)
    {
        var utcNow = time.GetUtcNow().UtcDateTime;
        var beat = await database.Heartbeats.FirstOrDefaultAsync(
            item => item.WorkerName == WorkerName,
            cancellationToken);
        if (beat is null)
        {
            database.Heartbeats.Add(new WorkerHeartbeat
            {
                Id = Guid.NewGuid(),
                WorkerName = WorkerName,
                SeenAtUtc = utcNow,
                Status = status,
                OverdueProcessed = overdueProcessed,
                Detail = detail
            });
        }
        else
        {
            beat.SeenAtUtc = utcNow;
            beat.Status = status;
            beat.OverdueProcessed = overdueProcessed;
            beat.Detail = detail;
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
