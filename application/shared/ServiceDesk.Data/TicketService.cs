using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ServiceDesk.Domain;

namespace ServiceDesk.Data;

public sealed class TicketService(AppDbContext database, TimeProvider time, ILogger<TicketService> logger)
{
    public async Task<PagedResult<TicketSummaryDto>> SearchAsync(
        TicketQuery query,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        var utcNow = time.GetUtcNow().UtcDateTime;
        var tickets = Visible(actor);
        if (query.Mine && actor.Role != UserRole.Employee)
        {
            tickets = tickets.Where(ticket => ticket.RequesterId == actor.Id || ticket.AssigneeId == actor.Id);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = EnumParser.Parse<TicketStatus>(query.Status, "invalid_status");
            tickets = tickets.Where(ticket => ticket.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Priority))
        {
            var priority = EnumParser.Parse<TicketPriority>(query.Priority, "invalid_priority");
            tickets = tickets.Where(ticket => ticket.Priority == priority);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = EnumParser.Parse<TicketCategory>(query.Category, "invalid_category");
            tickets = tickets.Where(ticket => ticket.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            if (term.StartsWith("SD-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(term.AsSpan(3), out var number))
            {
                tickets = tickets.Where(ticket =>
                    ticket.Number == number ||
                    ticket.Title.Contains(term) ||
                    ticket.Description.Contains(term));
            }
            else
            {
                tickets = tickets.Where(ticket =>
                    ticket.Title.Contains(term) ||
                    ticket.Description.Contains(term) ||
                    ticket.Requester.DisplayName.Contains(term));
            }
        }

        if (query.OverdueOnly)
        {
            tickets = tickets.Where(ticket =>
                ticket.DueAtUtc < utcNow &&
                ticket.Status != TicketStatus.Resolved &&
                ticket.Status != TicketStatus.Closed);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize <= 0 ? 20 : query.PageSize, 1, 50);
        var total = await tickets.CountAsync(cancellationToken);
        var items = await tickets
            .OrderByDescending(ticket => ticket.UpdatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketSummaryDto>(
            items.Select(ticket => ToSummary(ticket, utcNow)).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<TicketDetailDto> GetAsync(Guid id, UserAccount actor, CancellationToken cancellationToken)
    {
        var ticket = await LoadDetailAsync(id, tracking: false, cancellationToken);
        EnsureCanView(actor, ticket);
        return ToDetail(ticket, actor, time.GetUtcNow().UtcDateTime);
    }

    public async Task<TicketDetailDto> CreateAsync(
        CreateTicketRequest request,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        var title = RequireTitle(request.Title);
        var description = RequireDescription(request.Description);
        var priority = EnumParser.Parse<TicketPriority>(request.Priority, "invalid_priority");
        var category = EnumParser.Parse<TicketCategory>(request.Category, "invalid_category");
        var createdAt = time.GetUtcNow().UtcDateTime;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var max = await database.Tickets.MaxAsync(ticket => (int?)ticket.Number, cancellationToken) ?? 1000;
        var ticket = new Ticket
        {
            Id = Guid.NewGuid(),
            Number = max + 1,
            Title = title,
            Description = description,
            Priority = priority,
            Status = TicketStatus.Open,
            Category = category,
            RequesterId = actor.Id,
            CreatedAtUtc = createdAt,
            UpdatedAtUtc = createdAt,
            DueAtUtc = Sla.DueAt(createdAt, priority)
        };
        ticket.Events.Add(new TicketEvent
        {
            Id = Guid.NewGuid(),
            ActorId = actor.Id,
            Action = "Created",
            NewValue = $"{ticket.Status} / {ticket.Priority}",
            CreatedAtUtc = createdAt
        });
        database.Tickets.Add(ticket);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Ticket create conflict for {Username}", actor.Username);
            throw new ServiceDeskException(409, "ticket_conflict", "The ticket could not be saved. Submit it again.");
        }

        logger.LogInformation("Ticket {Number} created by {Username}", TicketNumbers.Format(ticket.Number), actor.Username);
        return await GetAsync(ticket.Id, actor, cancellationToken);
    }

    public async Task<TicketDetailDto> UpdateAsync(
        Guid id,
        UpdateTicketRequest request,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTrackedAsync(id, cancellationToken);
        EnsureCanView(actor, ticket);
        var utcNow = time.GetUtcNow().UtcDateTime;
        var isOwner = ticket.RequesterId == actor.Id;
        var isAgent = actor.Role is UserRole.Agent or UserRole.Administrator;
        if (!isAgent && !(actor.Role == UserRole.Employee && isOwner && ticket.Status == TicketStatus.Open))
        {
            throw new ServiceDeskException(403, "forbidden", "You cannot edit this ticket.");
        }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            var title = RequireTitle(request.Title);
            if (title != ticket.Title)
            {
                AddEvent(ticket, actor, "Updated title", ticket.Title, title, utcNow);
                ticket.Title = title;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Description))
        {
            var description = RequireDescription(request.Description);
            if (description != ticket.Description)
            {
                AddEvent(ticket, actor, "Updated description", null, "Description updated", utcNow);
                ticket.Description = description;
            }
        }

        if (isAgent && !string.IsNullOrWhiteSpace(request.Priority))
        {
            var priority = EnumParser.Parse<TicketPriority>(request.Priority, "invalid_priority");
            if (priority != ticket.Priority)
            {
                AddEvent(ticket, actor, "Updated priority", ticket.Priority.ToString(), priority.ToString(), utcNow);
                ticket.Priority = priority;
                if (ticket.Status is not TicketStatus.Resolved and not TicketStatus.Closed)
                {
                    ticket.DueAtUtc = Sla.DueAt(ticket.CreatedAtUtc, priority);
                    ticket.OverdueNotified = false;
                }
            }
        }

        if (isAgent && !string.IsNullOrWhiteSpace(request.Category))
        {
            var category = EnumParser.Parse<TicketCategory>(request.Category, "invalid_category");
            if (category != ticket.Category)
            {
                AddEvent(ticket, actor, "Updated category", ticket.Category.ToString(), category.ToString(), utcNow);
                ticket.Category = category;
            }
        }

        ticket.UpdatedAtUtc = utcNow;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Ticket {Number} updated by {Username}", TicketNumbers.Format(ticket.Number), actor.Username);
        return await GetAsync(ticket.Id, actor, cancellationToken);
    }

    public async Task<TicketDetailDto> AssignAsync(
        Guid id,
        AssignTicketRequest request,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        DirectoryService.EnsureAgent(actor);
        var ticket = await LoadTrackedAsync(id, cancellationToken);
        if (ticket.Status == TicketStatus.Closed)
        {
            throw new ServiceDeskException(400, "ticket_closed", "Closed tickets cannot be assigned. Reopen the ticket first.");
        }

        var assignee = await database.Users.FirstOrDefaultAsync(
            user => user.Id == request.AssigneeId && user.IsActive,
            cancellationToken);
        if (assignee is null || assignee.Role is not (UserRole.Agent or UserRole.Administrator))
        {
            throw new ServiceDeskException(400, "invalid_assignee", "Tickets can only be assigned to an active agent or administrator.");
        }

        var utcNow = time.GetUtcNow().UtcDateTime;
        var previousAssignee = ticket.Assignee?.DisplayName;
        var previousStatus = ticket.Status;
        ticket.AssigneeId = assignee.Id;
        ticket.Assignee = assignee;
        ticket.UpdatedAtUtc = utcNow;
        if (ticket.Status == TicketStatus.Open)
        {
            ticket.Status = TicketStatus.InProgress;
            AddEvent(ticket, actor, "Status changed", previousStatus.ToString(), ticket.Status.ToString(), utcNow);
        }

        AddEvent(ticket, actor, "Assigned", previousAssignee, assignee.DisplayName, utcNow);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Ticket {Number} assigned to {Assignee} by {Username}",
            TicketNumbers.Format(ticket.Number),
            assignee.Username,
            actor.Username);
        return await GetAsync(ticket.Id, actor, cancellationToken);
    }

    public async Task<TicketDetailDto> ChangeStatusAsync(
        Guid id,
        ChangeStatusRequest request,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTrackedAsync(id, cancellationToken);
        EnsureCanView(actor, ticket);
        var next = EnumParser.Parse<TicketStatus>(request.Status, "invalid_status");
        if (next == ticket.Status)
        {
            throw new ServiceDeskException(400, "invalid_transition", "The ticket is already in that status.");
        }

        if (!TicketWorkflow.CanActorApply(actor.Role, ticket.Status, next, ticket.RequesterId == actor.Id))
        {
            throw new ServiceDeskException(403, "invalid_transition", "That status change is not allowed.");
        }

        var utcNow = time.GetUtcNow().UtcDateTime;
        var previous = ticket.Status;
        ticket.Status = next;
        ticket.UpdatedAtUtc = utcNow;
        if (next == TicketStatus.Resolved)
        {
            ticket.ResolvedAtUtc ??= utcNow;
        }
        else if (next == TicketStatus.Closed)
        {
            ticket.ResolvedAtUtc ??= utcNow;
            ticket.ClosedAtUtc = utcNow;
        }
        else if (next is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.Pending)
        {
            ticket.ClosedAtUtc = null;
            if (previous is TicketStatus.Resolved or TicketStatus.Closed)
            {
                ticket.ResolvedAtUtc = null;
                ticket.OverdueNotified = false;
            }
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var statusValue = note is null ? next.ToString() : $"{next} ({note})";
        AddEvent(ticket, actor, "Status changed", previous.ToString(), statusValue, utcNow);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Ticket {Number} moved from {Previous} to {Next} by {Username}",
            TicketNumbers.Format(ticket.Number),
            previous,
            next,
            actor.Username);
        return await GetAsync(ticket.Id, actor, cancellationToken);
    }

    public async Task<TicketDetailDto> AddCommentAsync(
        Guid id,
        AddCommentRequest request,
        UserAccount actor,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTrackedAsync(id, cancellationToken);
        EnsureCanView(actor, ticket);
        var body = request.Body.Trim();
        if (body.Length is < 1 or > 2000)
        {
            throw new ServiceDeskException(400, "invalid_comment", "A comment must be 1 to 2000 characters.");
        }

        var isAgent = actor.Role is UserRole.Agent or UserRole.Administrator;
        if (request.IsInternal && !isAgent)
        {
            throw new ServiceDeskException(403, "forbidden", "Only agents can add internal comments.");
        }

        var utcNow = time.GetUtcNow().UtcDateTime;
        database.Comments.Add(new TicketComment
        {
            TicketId = ticket.Id,
            AuthorId = actor.Id,
            Body = body,
            IsInternal = request.IsInternal,
            CreatedAtUtc = utcNow
        });
        ticket.UpdatedAtUtc = utcNow;
        AddEvent(
            ticket,
            actor,
            request.IsInternal ? "Internal comment added" : "Comment added",
            null,
            null,
            utcNow);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Comment added to ticket {Number} by {Username}. Internal: {Internal}",
            TicketNumbers.Format(ticket.Number),
            actor.Username,
            request.IsInternal);
        return await GetAsync(ticket.Id, actor, cancellationToken);
    }

    public async Task<DashboardMetricsDto> GetMetricsAsync(UserAccount actor, CancellationToken cancellationToken)
    {
        var utcNow = time.GetUtcNow().UtcDateTime;
        var tickets = Visible(actor);
        var rows = await tickets
            .Select(ticket => new MetricRow(
                ticket.Status,
                ticket.Priority,
                ticket.Category,
                ticket.AssigneeId,
                ticket.CreatedAtUtc,
                ticket.ResolvedAtUtc,
                ticket.DueAtUtc))
            .ToListAsync(cancellationToken);

        bool Active(MetricRow row) => row.Status is not TicketStatus.Resolved and not TicketStatus.Closed;
        var resolvedSamples = rows.Where(row => row.ResolvedAtUtc is not null).ToList();
        double? mean = resolvedSamples.Count == 0
            ? null
            : Math.Round(resolvedSamples.Average(row => (row.ResolvedAtUtc!.Value - row.CreatedAtUtc).TotalHours), 1);

        var week = utcNow.AddDays(-7);
        return new DashboardMetricsDto(
            actor.Role == UserRole.Employee ? "mine" : "queue",
            rows.Count(row => row.Status == TicketStatus.Open),
            rows.Count(row => row.Status == TicketStatus.InProgress),
            rows.Count(row => row.Status == TicketStatus.Pending),
            rows.Count(row => row.Status == TicketStatus.Resolved),
            rows.Count(row => row.Status == TicketStatus.Closed),
            rows.Count(row => Active(row) && row.DueAtUtc < utcNow),
            rows.Count(row => row.AssigneeId is null && Active(row)),
            rows.Count(row => row.Priority == TicketPriority.Critical && Active(row)),
            mean,
            rows.Count(row => row.CreatedAtUtc >= week),
            rows.Count(row => row.ResolvedAtUtc >= week),
            Counts(Enum.GetValues<TicketPriority>(), priority => rows.Count(row => row.Priority == priority)),
            Counts(Enum.GetValues<TicketCategory>(), category => rows.Count(row => row.Category == category)));
    }

    private IQueryable<Ticket> Visible(UserAccount actor)
    {
        IQueryable<Ticket> tickets = database.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.Requester)
            .Include(ticket => ticket.Assignee);
        if (actor.Role == UserRole.Employee)
        {
            tickets = tickets.Where(ticket => ticket.RequesterId == actor.Id);
        }

        return tickets;
    }

    private async Task<Ticket> LoadTrackedAsync(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await database.Tickets
            .Include(item => item.Requester)
            .Include(item => item.Assignee)
            .Include(item => item.Comments)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return ticket ?? throw new ServiceDeskException(404, "not_found", "Ticket was not found.");
    }

    private async Task<Ticket> LoadDetailAsync(Guid id, bool tracking, CancellationToken cancellationToken)
    {
        IQueryable<Ticket> query = database.Tickets
            .Include(ticket => ticket.Requester)
            .Include(ticket => ticket.Assignee)
            .Include(ticket => ticket.Comments).ThenInclude(comment => comment.Author)
            .Include(ticket => ticket.Events).ThenInclude(history => history.Actor);
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        var ticket = await query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return ticket ?? throw new ServiceDeskException(404, "not_found", "Ticket was not found.");
    }

    private static void EnsureCanView(UserAccount actor, Ticket ticket)
    {
        if (actor.Role == UserRole.Employee && ticket.RequesterId != actor.Id)
        {
            throw new ServiceDeskException(403, "forbidden", "You can only view tickets you opened.");
        }
    }

    private void AddEvent(
        Ticket ticket,
        UserAccount actor,
        string action,
        string? oldValue,
        string? newValue,
        DateTime utcNow)
    {
        database.Events.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            ActorId = actor.Id,
            Action = action,
            OldValue = Fit(oldValue),
            NewValue = Fit(newValue),
            CreatedAtUtc = utcNow
        });
    }

    private static string? Fit(string? value) =>
        value is null ? null : value.Length <= 256 ? value : value[..256];

    private static TicketSummaryDto ToSummary(Ticket ticket, DateTime utcNow) => new(
        ticket.Id,
        TicketNumbers.Format(ticket.Number),
        ticket.Title,
        ticket.Priority.ToString(),
        ticket.Status.ToString(),
        ticket.Category.ToString(),
        ticket.Requester.DisplayName,
        ticket.Assignee?.DisplayName,
        ticket.CreatedAtUtc,
        ticket.UpdatedAtUtc,
        ticket.DueAtUtc,
        ticket.IsOverdueAt(utcNow));

    private static TicketDetailDto ToDetail(Ticket ticket, UserAccount actor, DateTime utcNow)
    {
        var comments = ticket.Comments
            .Where(comment => !comment.IsInternal || actor.Role != UserRole.Employee)
            .OrderBy(comment => comment.CreatedAtUtc)
            .Select(comment => new CommentDto(
                comment.Id,
                comment.Author.DisplayName,
                comment.Body,
                comment.IsInternal,
                comment.CreatedAtUtc))
            .ToList();
        var history = ticket.Events
            .Where(item => actor.Role != UserRole.Employee || !item.Action.StartsWith("Internal", StringComparison.Ordinal))
            .OrderByDescending(item => item.CreatedAtUtc)
            .Select(item => new HistoryDto(
                item.Id,
                item.Action,
                item.Actor?.DisplayName ?? "Ticket processor",
                item.OldValue,
                item.NewValue,
                item.CreatedAtUtc))
            .ToList();

        return new TicketDetailDto(
            ticket.Id,
            TicketNumbers.Format(ticket.Number),
            ticket.Title,
            ticket.Description,
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            ticket.Category.ToString(),
            ticket.RequesterId,
            ticket.Requester.DisplayName,
            ticket.AssigneeId,
            ticket.Assignee?.DisplayName,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            ticket.DueAtUtc,
            ticket.ResolvedAtUtc,
            ticket.ClosedAtUtc,
            ticket.IsOverdueAt(utcNow),
            comments,
            history);
    }

    private static string RequireTitle(string? value)
    {
        var title = value?.Trim() ?? "";
        if (title.Contains('\n') || title.Contains('\r'))
        {
            throw new ServiceDeskException(400, "invalid_title", "Title must be a single line.");
        }

        if (title.Length is < 8 or > 140)
        {
            throw new ServiceDeskException(400, "invalid_title", "Title must be 8 to 140 characters.");
        }

        return title;
    }

    private static string RequireDescription(string? value)
    {
        var description = value?.Trim() ?? "";
        if (description.Length is < 10 or > 4000)
        {
            throw new ServiceDeskException(400, "invalid_description", "Description must be 10 to 4000 characters.");
        }

        return description;
    }

    private static IReadOnlyList<NamedCountDto> Counts<TEnum>(IEnumerable<TEnum> values, Func<TEnum, int> count)
        where TEnum : struct, Enum =>
        values.Select(value => new NamedCountDto(value.ToString(), count(value))).ToList();

    private sealed record MetricRow(
        TicketStatus Status,
        TicketPriority Priority,
        TicketCategory Category,
        Guid? AssigneeId,
        DateTime CreatedAtUtc,
        DateTime? ResolvedAtUtc,
        DateTime DueAtUtc);
}
