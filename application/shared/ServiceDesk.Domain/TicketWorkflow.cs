namespace ServiceDesk.Domain;

public static class TicketWorkflow
{
    private static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> Allowed =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            [TicketStatus.Open] = [TicketStatus.InProgress, TicketStatus.Pending, TicketStatus.Resolved],
            [TicketStatus.InProgress] = [TicketStatus.Open, TicketStatus.Pending, TicketStatus.Resolved],
            [TicketStatus.Pending] = [TicketStatus.InProgress, TicketStatus.Resolved],
            [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.InProgress],
            [TicketStatus.Closed] = [TicketStatus.InProgress]
        };

    public static bool CanTransition(TicketStatus from, TicketStatus to) =>
        Allowed.TryGetValue(from, out var next) && next.Contains(to);

    public static bool CanActorApply(UserRole role, TicketStatus from, TicketStatus to, bool isRequester)
    {
        if (!CanTransition(from, to))
        {
            return false;
        }

        if (role is UserRole.Agent or UserRole.Administrator)
        {
            return true;
        }

        return role == UserRole.Employee
            && isRequester
            && from == TicketStatus.Resolved
            && to == TicketStatus.Closed;
    }
}
