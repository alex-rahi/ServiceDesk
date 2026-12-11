using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ServiceDesk.Web;

public sealed class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ApiException exception)
        {
            return;
        }

        if (exception.StatusCode == 401)
        {
            context.Result = new RedirectToActionResult("Login", "Account", new { expired = true });
            context.ExceptionHandled = true;
            return;
        }

        var viewData = new ViewDataDictionary<string>(new EmptyModelMetadataProvider(), context.ModelState)
        {
            Model = exception.Message
        };
        viewData["Title"] = "Service unavailable";
        context.Result = new ViewResult
        {
            ViewName = "~/Views/Shared/ApiError.cshtml",
            ViewData = viewData
        };
        context.ExceptionHandled = true;
    }
}

public sealed class ProgramBootstrap
{
    public static void Configure(WebApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews(options => options.Filters.Add<ApiExceptionFilter>());
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/Denied";
                options.Cookie.Name = "servicedesk.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
            });
        builder.Services.AddAuthorization();
        var apiBase = builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5080";
        builder.Services.AddHttpClient<ServiceDeskApiClient>(client =>
        {
            client.BaseAddress = new Uri(apiBase.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Api:TimeoutSeconds", 15));
        });
    }
}
