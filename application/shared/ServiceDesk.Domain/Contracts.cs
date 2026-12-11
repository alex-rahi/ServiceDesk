namespace ServiceDesk.Domain;

public sealed class LoginRequest
{
    public string Username { get; set; } = "";

    public string Password { get; set; } = "";
}

public sealed class CreateTicketRequest
{
    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    public string Priority { get; set; } = "Medium";

    public string Category { get; set; } = "Software";
}

public sealed class UpdateTicketRequest
{
    public string? Title { get; set; }

    public string? Description { get; set; }

    public string? Priority { get; set; }

    public string? Category { get; set; }
}

public sealed class AssignTicketRequest
{
    public Guid AssigneeId { get; set; }
}

public sealed class ChangeStatusRequest
{
    public string Status { get; set; } = "";

    public string? Note { get; set; }
}

public sealed class AddCommentRequest
{
    public string Body { get; set; } = "";

    public bool IsInternal { get; set; }
}

public sealed class CreateUserRequest
{
    public string Username { get; set; } = "";

    public string Email { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Department { get; set; } = "";

    public string Role { get; set; } = "";

    public string Password { get; set; } = "";
}

public sealed record TicketQuery(
    string? Search,
    string? Status,
    string? Priority,
    string? Category,
    bool Mine,
    bool OverdueOnly,
    int Page = 1,
    int PageSize = 20);

public sealed record ApiErrorDto(string Code, string Message);

public sealed record UserSummaryDto(
    Guid Id,
    string Username,
    string DisplayName,
    string Email,
    string Department,
    string Role,
    bool IsActive);

public sealed record LoginResponseDto(string Token, DateTime ExpiresAtUtc, UserSummaryDto User);

public sealed record TicketSummaryDto(
    Guid Id,
    string Number,
    string Title,
    string Priority,
    string Status,
    string Category,
    string Requester,
    string? Assignee,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime DueAtUtc,
    bool IsOverdue);

public sealed record CommentDto(
    Guid Id,
    string Author,
    string Body,
    bool IsInternal,
    DateTime CreatedAtUtc);

public sealed record HistoryDto(
    Guid Id,
    string Action,
    string? Actor,
    string? OldValue,
    string? NewValue,
    DateTime CreatedAtUtc);

public sealed record TicketDetailDto(
    Guid Id,
    string Number,
    string Title,
    string Description,
    string Priority,
    string Status,
    string Category,
    Guid RequesterId,
    string Requester,
    Guid? AssigneeId,
    string? Assignee,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime DueAtUtc,
    DateTime? ResolvedAtUtc,
    DateTime? ClosedAtUtc,
    bool IsOverdue,
    IReadOnlyList<CommentDto> Comments,
    IReadOnlyList<HistoryDto> History);

public sealed record NamedCountDto(string Name, int Count);

public sealed record DashboardMetricsDto(
    string Scope,
    int Open,
    int InProgress,
    int Pending,
    int Resolved,
    int Closed,
    int Overdue,
    int Unassigned,
    int CriticalActive,
    double? MeanResolutionHours,
    int CreatedLast7Days,
    int ResolvedLast7Days,
    IReadOnlyList<NamedCountDto> ByPriority,
    IReadOnlyList<NamedCountDto> ByCategory);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record ComponentStatusDto(
    string Name,
    string Status,
    string Detail,
    int? ResponseMilliseconds,
    bool Simulated);

public sealed record IncidentDto(
    string Source,
    string Severity,
    string Summary,
    DateTime OccurredAtUtc,
    bool Simulated);

public sealed record InfrastructureStatusDto(
    string EnvironmentName,
    string DataOrigin,
    DateTime CheckedAtUtc,
    IReadOnlyList<ComponentStatusDto> Components,
    IReadOnlyList<IncidentDto> Incidents);
