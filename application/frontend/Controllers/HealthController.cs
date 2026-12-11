using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ServiceDesk.Web.Controllers;

[Authorize(Roles = "Agent,Administrator")]
public sealed class HealthController(ServiceDeskApiClient api) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var status = await api.GetInfrastructureAsync(cancellationToken);
        return View(status);
    }
}
