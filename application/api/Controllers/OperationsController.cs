using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Api.Controllers;

[ApiController]
[Authorize]
public sealed class OperationsController(
    TicketService tickets,
    DirectoryService directory,
    InfrastructureHealthService health) : ControllerBase
{
    [HttpGet("api/dashboard")]
    public async Task<DashboardMetricsDto> Dashboard(CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await tickets.GetMetricsAsync(actor, cancellationToken);
    }

    [HttpGet("api/infrastructure")]
    [Authorize(Roles = "Agent,Administrator")]
    public Task<InfrastructureStatusDto> Infrastructure(CancellationToken cancellationToken) =>
        health.GetAsync(cancellationToken);

    [HttpGet("api/users")]
    [Authorize(Roles = "Agent,Administrator")]
    public async Task<IReadOnlyList<UserSummaryDto>> Users(CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        return await directory.ListAsync(actor, cancellationToken);
    }

    [HttpPost("api/users")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<UserSummaryDto>> CreateUser([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        var actor = await CurrentUser(cancellationToken);
        var created = await directory.CreateAsync(request, actor, cancellationToken);
        return Created($"/api/users/{created.Id}", created);
    }

    private async Task<UserAccount> CurrentUser(CancellationToken cancellationToken)
    {
        var userId = DirectoryService.RequireUserId(User);
        return await directory.RequireAsync(userId, cancellationToken);
    }
}
