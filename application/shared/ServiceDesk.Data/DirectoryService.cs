using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ServiceDesk.Domain;

namespace ServiceDesk.Data;

public sealed class DirectoryService(AppDbContext database)
{
    public async Task<UserAccount> AuthenticateAsync(string username, string password, CancellationToken cancellationToken)
    {
        var normalized = username.Trim();
        var user = await database.Users
            .FirstOrDefaultAsync(candidate => candidate.Username == normalized, cancellationToken);

        var hash = user?.PasswordHash ?? PasswordHasher.DummyHash;
        var matches = PasswordHasher.Verify(password, hash);
        if (user is null || !user.IsActive || !matches)
        {
            throw new ServiceDeskException(401, "invalid_credentials", "Username or password is incorrect.");
        }

        return user;
    }

    public async Task<UserAccount> RequireAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await database.Users.FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw new ServiceDeskException(401, "invalid_session", "The signed-in account is no longer active.");
        }

        return user;
    }

    public static Guid RequireUserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirst("sub")?.Value ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(value, out var userId))
        {
            throw new ServiceDeskException(401, "invalid_session", "The access token does not contain an account id.");
        }

        return userId;
    }

    public async Task<IReadOnlyList<UserSummaryDto>> ListAsync(UserAccount actor, CancellationToken cancellationToken)
    {
        EnsureAgent(actor);
        var users = await database.Users
            .AsNoTracking()
            .OrderBy(user => user.DisplayName)
            .ToListAsync(cancellationToken);
        return users.Select(ToSummary).ToList();
    }

    public async Task<UserSummaryDto> CreateAsync(CreateUserRequest request, UserAccount actor, CancellationToken cancellationToken)
    {
        if (actor.Role != UserRole.Administrator)
        {
            throw new ServiceDeskException(403, "forbidden", "Only an administrator can create accounts.");
        }

        var username = request.Username.Trim().ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();
        var displayName = request.DisplayName.Trim();
        var department = request.Department.Trim();
        if (!IsUsername(username))
        {
            throw new ServiceDeskException(400, "invalid_username", "Username must be 3-64 characters of lowercase letters, numbers, or dots.");
        }

        if (email.Length is < 6 or > 128 || !email.Contains('@') || email.EndsWith("@", StringComparison.Ordinal))
        {
            throw new ServiceDeskException(400, "invalid_email", "Email address is not valid.");
        }

        if (displayName.Length is < 2 or > 128 || department.Length is < 2 or > 128)
        {
            throw new ServiceDeskException(400, "invalid_profile", "Display name and department are required.");
        }

        if (request.Password.Length is < 12 or > 128)
        {
            throw new ServiceDeskException(400, "weak_password", "Password must be 12 to 128 characters.");
        }

        var role = EnumParser.Parse<UserRole>(request.Role, "invalid_role");
        var exists = await database.Users.AnyAsync(
            user => user.Username == username || user.Email == email,
            cancellationToken);
        if (exists)
        {
            throw new ServiceDeskException(409, "account_exists", "An account with that username or email already exists.");
        }

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            DisplayName = displayName,
            Department = department,
            Role = role,
            PasswordHash = PasswordHasher.Hash(request.Password),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        database.Users.Add(user);
        await database.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public static UserSummaryDto ToSummary(UserAccount user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.Email,
        user.Department,
        user.Role.ToString(),
        user.IsActive);

    public static void EnsureAgent(UserAccount actor)
    {
        if (actor.Role is not (UserRole.Agent or UserRole.Administrator))
        {
            throw new ServiceDeskException(403, "forbidden", "This action requires a service desk agent or administrator.");
        }
    }

    private static bool IsUsername(string username)
    {
        if (username.Length is < 3 or > 64)
        {
            return false;
        }

        return username.All(character => char.IsAsciiLetterLower(character) || char.IsDigit(character) || character == '.');
    }
}
