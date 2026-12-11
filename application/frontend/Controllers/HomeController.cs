using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ServiceDesk.Web.Controllers;

[Authorize]
public sealed class HomeController(ServiceDeskApiClient api) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var metrics = await api.GetDashboardAsync(cancellationToken);
        var recent = await api.SearchTicketsAsync(null, null, null, null, false, false, 1, 6, cancellationToken);
        return View(new DashboardViewModel { Metrics = metrics, Recent = recent.Items });
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
