using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceDesk.Domain;

namespace ServiceDesk.Web;

public sealed class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class ServiceDeskApiClient(HttpClient http, IHttpContextAccessor httpContextAccessor)
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new UtcDateTimeJsonConverter());
        return options;
    }

    public Task<LoginResponseDto> LoginAsync(string username, string password, CancellationToken cancellationToken) =>
        SendAsync<LoginResponseDto>(Create(HttpMethod.Post, "api/auth/login", authenticated: false), new LoginRequest
        {
            Username = username,
            Password = password
        }, cancellationToken);

    public Task<DashboardMetricsDto> GetDashboardAsync(CancellationToken cancellationToken) =>
        SendAsync<DashboardMetricsDto>(Create(HttpMethod.Get, "api/dashboard"), null, cancellationToken);

    public Task<PagedResult<TicketSummaryDto>> SearchTicketsAsync(
        string? search,
        string? status,
        string? priority,
        string? category,
        bool mine,
        bool overdue,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var parts = new List<string>
        {
            $"page={page}",
            $"pageSize={pageSize}"
        };
        Add(parts, "q", search);
        Add(parts, "status", status);
        Add(parts, "priority", priority);
        Add(parts, "category", category);
        if (mine)
        {
            parts.Add("mine=true");
        }

        if (overdue)
        {
            parts.Add("overdue=true");
        }

        return SendAsync<PagedResult<TicketSummaryDto>>(Create(HttpMethod.Get, "api/tickets?" + string.Join('&', parts)), null, cancellationToken);
    }

    public Task<TicketDetailDto> GetTicketAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync<TicketDetailDto>(Create(HttpMethod.Get, $"api/tickets/{id}"), null, cancellationToken);

    public Task<TicketDetailDto> CreateTicketAsync(CreateTicketRequest request, CancellationToken cancellationToken) =>
        SendAsync<TicketDetailDto>(Create(HttpMethod.Post, "api/tickets"), request, cancellationToken);

    public Task<TicketDetailDto> AssignAsync(Guid id, Guid assigneeId, CancellationToken cancellationToken) =>
        SendAsync<TicketDetailDto>(Create(HttpMethod.Post, $"api/tickets/{id}/assign"), new AssignTicketRequest { AssigneeId = assigneeId }, cancellationToken);

    public Task<TicketDetailDto> ChangeStatusAsync(Guid id, string status, string? note, CancellationToken cancellationToken) =>
        SendAsync<TicketDetailDto>(Create(HttpMethod.Post, $"api/tickets/{id}/status"), new ChangeStatusRequest { Status = status, Note = note }, cancellationToken);

    public Task<TicketDetailDto> CommentAsync(Guid id, string body, bool isInternal, CancellationToken cancellationToken) =>
        SendAsync<TicketDetailDto>(Create(HttpMethod.Post, $"api/tickets/{id}/comments"), new AddCommentRequest { Body = body, IsInternal = isInternal }, cancellationToken);

    public Task<InfrastructureStatusDto> GetInfrastructureAsync(CancellationToken cancellationToken) =>
        SendAsync<InfrastructureStatusDto>(Create(HttpMethod.Get, "api/infrastructure"), null, cancellationToken);

    public Task<IReadOnlyList<UserSummaryDto>> GetUsersAsync(CancellationToken cancellationToken) =>
        SendAsync<IReadOnlyList<UserSummaryDto>>(Create(HttpMethod.Get, "api/users"), null, cancellationToken);

    public Task<UserSummaryDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken) =>
        SendAsync<UserSummaryDto>(Create(HttpMethod.Post, "api/users"), request, cancellationToken);

    public async Task GetReadyAsync(CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(Create(HttpMethod.Get, "health/ready", authenticated: false), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApiException((int)response.StatusCode, "The API readiness check failed.");
        }
    }

    private HttpRequestMessage Create(HttpMethod method, string url, bool authenticated = true)
    {
        var request = new HttpRequestMessage(method, url);
        if (!authenticated)
        {
            return request;
        }

        var token = httpContextAccessor.HttpContext?.User.FindFirst("access_token")?.Value;
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return request;
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, object? body, CancellationToken cancellationToken)
    {
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
                return payload ?? throw new ApiException((int)response.StatusCode, "The API returned an empty response.");
            }

            throw new ApiException((int)response.StatusCode, await ReadErrorAsync(response, cancellationToken));
        }
        catch (ApiException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            throw new ApiException(503, "The ServiceDesk API is unreachable.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(504, "The ServiceDesk API did not respond before the timeout.");
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiErrorDto>(JsonOptions, cancellationToken);
            if (!string.IsNullOrWhiteSpace(error?.Message))
            {
                return error.Message;
            }
        }
        catch (JsonException)
        {
        }

        return $"The API returned HTTP {(int)response.StatusCode}.";
    }

    private static void Add(List<string> parts, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parts.Add($"{name}={Uri.EscapeDataString(value.Trim())}");
        }
    }
}
