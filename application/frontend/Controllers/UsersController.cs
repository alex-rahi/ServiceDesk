using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceDesk.Domain;

namespace ServiceDesk.Web.Controllers;

[Authorize(Roles = "Administrator")]
public sealed class UsersController(ServiceDeskApiClient api) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var users = await api.GetUsersAsync(cancellationToken);
        return View(new DirectoryViewModel { Users = users });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await api.CreateUserAsync(request, cancellationToken);
            TempData["Message"] = $"Account {created.Username} was created.";
        }
        catch (ApiException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
