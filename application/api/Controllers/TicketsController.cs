using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tickets")]
public sealed class TicketsController(TicketService tickets, DirectoryService directory) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<TicketSummaryDto>> Search(
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? category,
        [FromQuery] bool mine,
        [FromQuery] bool overdue,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.SearchAsync(
            new TicketQuery(q, status, priority, category, mine, overdue, page, pageSize),
            actor,
            cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public async Task<TicketDetailDto> Get(Guid id, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.GetAsync(id, actor, cancellationToken);
    }

    [HttpPost]
    public async Task<ActionResult<TicketDetailDto>> Create([FromBody] CreateTicketRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        var created = await tickets.CreateAsync(request, actor, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<TicketDetailDto> Update(Guid id, [FromBody] UpdateTicketRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.UpdateAsync(id, request, actor, cancellationToken);
    }

    [HttpPost("{id:guid}/assign")]
    public async Task<TicketDetailDto> Assign(Guid id, [FromBody] AssignTicketRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.AssignAsync(id, request, actor, cancellationToken);
    }

    [HttpPost("{id:guid}/status")]
    public async Task<TicketDetailDto> ChangeStatus(Guid id, [FromBody] ChangeStatusRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.ChangeStatusAsync(id, request, actor, cancellationToken);
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<TicketDetailDto> Comment(Guid id, [FromBody] AddCommentRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.AddCommentAsync(id, request, actor, cancellationToken);
    }

    private async Task<UserAccount> CurrentUser(CancellationToken cancellationToken)
    {
        var userId = DirectoryService.RequireUserId(User);
        return await directory.RequireAsync(userId, cancellationToken);
    }
}
