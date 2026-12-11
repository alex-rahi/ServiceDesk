var builder = WebApplication.CreateBuilder(args);
ServiceDesk.Web.ProgramBootstrap.Configure(builder);
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; style-src 'self'; script-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/health/live", () => Results.Text("ok")).AllowAnonymous();
app.MapGet("/health/ready", async (ServiceDesk.Web.ServiceDeskApiClient api, CancellationToken cancellationToken) =>
{
    try
    {
        await api.GetReadyAsync(cancellationToken);
        return Results.Text("ok");
    }
    catch (ServiceDesk.Web.ApiException)
    {
        return Results.Text("api unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();
app.Run();
