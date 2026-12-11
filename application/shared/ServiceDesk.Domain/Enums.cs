namespace ServiceDesk.Domain;

public enum TicketPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum TicketStatus
{
    Open = 0,
    InProgress = 1,
    Pending = 2,
    Resolved = 3,
    Closed = 4
}

public enum UserRole
{
    Employee = 0,
    Agent = 1,
    Administrator = 2
}

public enum TicketCategory
{
    Hardware = 0,
    Software = 1,
    Access = 2,
    Network = 3,
    Email = 4,
    Account = 5
}
