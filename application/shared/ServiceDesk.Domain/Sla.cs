namespace ServiceDesk.Domain;

public static class Sla
{
    public static TimeSpan DueWithin(TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => TimeSpan.FromHours(4),
        TicketPriority.High => TimeSpan.FromHours(8),
        TicketPriority.Medium => TimeSpan.FromHours(24),
        TicketPriority.Low => TimeSpan.FromHours(72),
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Priority is not recognized.")
    };

    public static DateTime DueAt(DateTime createdAtUtc, TicketPriority priority) =>
        createdAtUtc.Add(DueWithin(priority));
}
