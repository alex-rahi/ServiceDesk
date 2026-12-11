using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceDesk.Domain;

namespace ServiceDesk.Web.Controllers;

[Authorize]
public sealed class TicketsController(ServiceDeskApiClient api) : Controller
{
    public async Task<IActionResult> Index(
        string? q,
        string? status,
        string? priority,
        string? category,
        bool mine,
        bool overdue,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await api.SearchTicketsAsync(q, status, priority, category, mine, overdue, page, 20, cancellationToken);
        return View(new TicketListViewModel
        {
            Result = result,
            Search = q,
            Status = status,
            Priority = priority,
            Category = category,
            Mine = mine,
            Overdue = overdue
        });
    }

    [HttpGet]
    public IActionResult Create() => View(new CreateTicketRequest());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateTicketRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await api.CreateTicketAsync(request, cancellationToken);
            TempData["Message"] = $"{created.Number} was opened.";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (ApiException exception)
        {
            TempData["Error"] = exception.Message;
            return View(request);
        }
    }

    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await api.GetTicketAsync(id, cancellationToken);
        IReadOnlyList<UserSummaryDto> agents = [];
        if (User.IsInRole("Agent") || User.IsInRole("Administrator"))
        {
            agents = await api.GetUsersAsync(cancellationToken);
        }

        return View(new TicketDetailsViewModel { Ticket = ticket, Agents = agents });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Agent,Administrator")]
    public async Task<IActionResult> Assign(Guid id, Guid assigneeId, CancellationToken cancellationToken)
    {
        if (assigneeId == Guid.Empty)
        {
            TempData["Error"] = "Choose an assignee.";
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await api.AssignAsync(id, assigneeId, cancellationToken);
            TempData["Message"] = "Ticket assignment saved.";
        }
        catch (ApiException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(Guid id, string status, string? note, CancellationToken cancellationToken)
    {
        try
        {
            await api.ChangeStatusAsync(id, status, note, cancellationToken);
            TempData["Message"] = "Ticket status saved.";
        }
        catch (ApiException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(Guid id, string body, bool isInternal, CancellationToken cancellationToken)
    {
        try
        {
            await api.CommentAsync(id, body, isInternal, cancellationToken);
            TempData["Message"] = "Comment added.";
        }
        catch (ApiException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
