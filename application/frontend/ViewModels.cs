using ServiceDesk.Domain;

namespace ServiceDesk.Web;

public static class Formatting
{
    public static string When(DateTime value) => UtcStamp.Format(value);

    public static string Status(string status) => status == "InProgress" ? "In Progress" : status;

    public static string Hours(double? hours) => hours is null ? "—" : $"{hours:0.0} h";
}

public sealed class LoginViewModel
{
    public string Username { get; set; } = "";

    public string? ReturnUrl { get; set; }

    public string? Error { get; set; }

    public bool ShowHints { get; set; }
}

public sealed class DashboardViewModel
{
    public required DashboardMetricsDto Metrics { get; init; }

    public required IReadOnlyList<TicketSummaryDto> Recent { get; init; }
}

public sealed class TicketListViewModel
{
    public required PagedResult<TicketSummaryDto> Result { get; init; }

    public string? Search { get; init; }

    public string? Status { get; init; }

    public string? Priority { get; init; }

    public string? Category { get; init; }

    public bool Mine { get; init; }

    public bool Overdue { get; init; }
}

public sealed class TicketDetailsViewModel
{
    public required TicketDetailDto Ticket { get; init; }

    public IReadOnlyList<UserSummaryDto> Agents { get; init; } = [];
}

public sealed class DirectoryViewModel
{
    public required IReadOnlyList<UserSummaryDto> Users { get; init; }

    public string? Error { get; init; }
}
