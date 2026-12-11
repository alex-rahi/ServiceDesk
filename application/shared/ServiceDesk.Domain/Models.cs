using System.Text.Json.Serialization;

namespace ServiceDesk.Domain;

public sealed class UserAccount
{
    public Guid Id { get; set; }

    public string Username { get; set; } = "";

    public string Email { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Department { get; set; } = "";

    [JsonIgnore]
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<Ticket> RequestedTickets { get; set; } = new List<Ticket>();

    public ICollection<Ticket> AssignedTickets { get; set; } = new List<Ticket>();
}

public sealed class Ticket
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    public TicketPriority Priority { get; set; }

    public TicketStatus Status { get; set; }

    public TicketCategory Category { get; set; }

    public Guid RequesterId { get; set; }

    public UserAccount Requester { get; set; } = null!;

    public Guid? AssigneeId { get; set; }

    public UserAccount? Assignee { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime DueAtUtc { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    public bool OverdueNotified { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();

    public ICollection<TicketEvent> Events { get; set; } = new List<TicketEvent>();

    public bool IsOverdueAt(DateTime utcNow) =>
        DueAtUtc < utcNow && Status is not TicketStatus.Resolved and not TicketStatus.Closed;
}

public sealed class TicketComment
{
    public Guid Id { get; set; }

    public Guid TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;

    public Guid AuthorId { get; set; }

    public UserAccount Author { get; set; } = null!;

    public string Body { get; set; } = "";

    public bool IsInternal { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

public sealed class TicketEvent
{
    public Guid Id { get; set; }

    public Guid TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;

    public Guid? ActorId { get; set; }

    public UserAccount? Actor { get; set; }

    public string Action { get; set; } = "";

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

public sealed class NotificationLog
{
    public Guid Id { get; set; }

    public Guid? TicketId { get; set; }

    public string Channel { get; set; } = "Log";

    public string Message { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }
}

public sealed class WorkerHeartbeat
{
    public Guid Id { get; set; }

    public string WorkerName { get; set; } = "";

    public DateTime SeenAtUtc { get; set; }

    public string Status { get; set; } = "Running";

    public int OverdueProcessed { get; set; }

    public string? Detail { get; set; }
}
