using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ServiceDesk.Domain;

namespace ServiceDesk.Tests;

public sealed class ServiceDeskApiFactory : WebApplicationFactory<Program>
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"servicedesk-api-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["Database:UseMigrations"] = "false",
                ["Database:SeedDemo"] = "true",
                ["Demo:Password"] = "ServiceDesk!Demo1",
                ["Auth:SigningKey"] = "development-signing-key-change-me-before-any-shared-environment",
                ["ConnectionStrings:Sqlite"] = $"Data Source={_path}",
                ["ServiceDesk:EnvironmentName"] = "Test"
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        TryDelete(_path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}

public class ApiTests : IClassFixture<ServiceDeskApiFactory>
{
    private readonly ServiceDeskApiFactory _factory;

    public ApiTests(ServiceDeskApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LivenessAndReadinessRespond()
    {
        using var client = _factory.CreateClient();
        var live = await client.GetAsync("/health/live");
        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task TicketsRequireATokenAndEmployeesOnlySeeTheirOwn()
    {
        using var client = _factory.CreateClient();
        var anonymous = await client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var badLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = "jordan.lee",
            Password = "wrong-password"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);
        var body = await badLogin.Content.ReadAsStringAsync();
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PasswordHash", body, StringComparison.Ordinal);

        using var jordan = await SignedIn("jordan.lee");
        using var casey = await SignedIn("casey.nguyen");
        var created = await jordan.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            Title = "Keyboard repeats characters",
            Description = "The laptop keyboard types the same character until the key is pressed again.",
            Priority = "Low",
            Category = "Hardware"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await created.Content.ReadFromJsonAsync<TicketDetailDto>();
        Assert.NotNull(ticket);

        var hidden = await casey.GetAsync($"/api/tickets/{ticket!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, hidden.StatusCode);

        var search = await jordan.GetAsync("/api/tickets?q=' OR 1=1 --");
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);

        var users = await jordan.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);
    }

    [Fact]
    public async Task InfrastructureReportIsMeasuredAndOmitsSecrets()
    {
        using var client = await SignedIn("sam.patel");
        var response = await client.GetAsync("/api/infrastructure");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<InfrastructureStatusDto>();
        Assert.NotNull(payload);
        Assert.Equal("Measured", payload!.DataOrigin);
        Assert.Contains(payload.Components, component => component.Name == "Database" && component.Status == "Healthy" && !component.Simulated);
        Assert.Contains(payload.Components, component => component.Name == "Windows Service" && component.Status == "NotReported");
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("PasswordHash", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ServiceDesk!Demo1", text, StringComparison.Ordinal);
    }

    private async Task<HttpClient> SignedIn(string username)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = username,
            Password = "ServiceDesk!Demo1"
        });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);
        return client;
    }
}
