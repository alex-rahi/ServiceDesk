using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Api;

public sealed class TokenService(IConfiguration configuration)
{
    public LoginResponseDto Create(UserAccount user)
    {
        var hours = Math.Clamp(configuration.GetValue<int?>("Auth:LifetimeHours") ?? configuration.GetValue("Auth:TokenHours", 8), 1, 24);
        var expires = DateTime.UtcNow.AddHours(hours);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Username),
            new("role", user.Role.ToString()),
            new("name", user.DisplayName)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(RequiredSigningKey(configuration)));
        var token = new JwtSecurityToken(
            issuer: configuration["Auth:Issuer"] ?? "ServiceDesk",
            audience: configuration["Auth:Audience"] ?? "ServiceDesk",
            claims: claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5),
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        return new LoginResponseDto(encoded, expires, DirectoryService.ToSummary(user));
    }

    public static string RequiredSigningKey(IConfiguration configuration)
    {
        var key = configuration["Auth:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException("Auth:SigningKey must be configured with at least 32 bytes.");
        }

        return key;
    }
}
