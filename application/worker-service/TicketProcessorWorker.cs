using ServiceDesk.Data;

namespace ServiceDesk.Worker;

public sealed class TicketProcessorWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<TicketProcessorWorker> logger,
    TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = Math.Clamp(configuration.GetValue("Worker:IntervalSeconds", 60), 5, 3600);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<OverdueProcessor>();
                var processed = await processor.ProcessAsync(stoppingToken);
                await processor.RecordHeartbeatAsync(processed, "Running", null, stoppingToken);
                logger.LogInformation("Ticket processor completed. Overdue notifications written: {Count}", processed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Ticket processor iteration failed");
                await TryRecordErrorAsync(exception, stoppingToken);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(interval), time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task TryRecordErrorAsync(Exception exception, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<OverdueProcessor>();
            var detail = exception.GetType().Name;
            await processor.RecordHeartbeatAsync(0, "Error", detail, cancellationToken);
        }
        catch (Exception heartbeatError)
        {
            logger.LogError(heartbeatError, "Ticket processor could not record a heartbeat");
        }
    }
}
