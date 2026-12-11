using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(DirectoryService directory, TokenService tokens) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ServiceDeskException(400, "invalid_credentials", "Username and password are required.");
        }

        var user = await directory.AuthenticateAsync(request.Username, request.Password, cancellationToken);
        return tokens.Create(user);
    }
}
