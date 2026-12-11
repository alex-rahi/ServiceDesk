using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ServiceDesk.Web.Controllers;

public sealed class AccountController(ServiceDeskApiClient api, IConfiguration configuration) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl, bool expired = false)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl,
            ShowHints = configuration.GetValue("Demo:ShowHints", false),
            Error = expired ? "Your session has expired. Sign in again." : null
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string username, string password, string? returnUrl, CancellationToken cancellationToken)
    {
        var model = new LoginViewModel
        {
            Username = username,
            ReturnUrl = returnUrl,
            ShowHints = configuration.GetValue("Demo:ShowHints", false)
        };
        try
        {
            var session = await api.LoginAsync(username, password, cancellationToken);
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, session.User.Id.ToString()),
                new(ClaimTypes.Name, session.User.DisplayName),
                new(ClaimTypes.Role, session.User.Role),
                new("username", session.User.Username),
                new("access_token", session.Token)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }
        catch (ApiException exception)
        {
            model.Error = exception.Message;
            return View(model);
        }
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Denied() => View();
}
