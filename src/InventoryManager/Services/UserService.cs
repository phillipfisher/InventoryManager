using System.Security.Claims;
using InventoryManager.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryManager.Services;

/// <summary>
/// User accounts. Accounts are managed only from the server command line (see <see cref="UserCli"/>);
/// the web app can only sign people in.
/// </summary>
/// <remarks>
/// Passwords are stored with ASP.NET Core Identity's hasher (format v3): PBKDF2 with HMAC-SHA512,
/// a random 128-bit salt per password, 600,000 iterations (OWASP 2023+ guidance), with the salt and
/// iteration count stored inside the hash. Older/weaker hashes are upgraded automatically at next sign-in.
/// </remarks>
public sealed class UserService(IDbContextFactory<InventoryDbContext> dbFactory)
{
    public const int MinPasswordLength = 8;
    public const string StampClaim = "stamp";

    private static readonly PasswordHasher<User> Hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 600_000,
    }));

    public static string? ValidatePassword(string? password) =>
        string.IsNullOrEmpty(password) || password.Length < MinPasswordLength
            ? $"Password must be at least {MinPasswordLength} characters."
            : null;

    public static string? ValidateUsername(string? username)
    {
        username = username?.Trim() ?? "";
        if (username.Length is < 2 or > 50) return "Username must be 2–50 characters.";
        if (!username.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or '@'))
            return "Username may only contain letters, digits, '.', '_', '-' and '@'.";
        return null;
    }

    public async Task<List<User>> ListAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().OrderBy(u => u.Username).ToListAsync();
    }

    public async Task<(User? User, string? Error)> CreateAsync(string username, string password, string? displayName = null)
    {
        username = username.Trim();
        if (ValidateUsername(username) is { } uerr) return (null, uerr);
        if (ValidatePassword(password) is { } perr) return (null, perr);

        await using var db = await dbFactory.CreateDbContextAsync();
        if (await db.Users.AnyAsync(u => u.Username == username)) return (null, $"User '{username}' already exists.");

        var user = new User { Username = username, DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim() };
        user.PasswordHash = Hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return (user, null);
    }

    /// <summary>Returns the user if the username/password match an active account.</summary>
    public async Task<User?> VerifyAsync(string username, string password)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
        if (user is null || !user.IsActive)
        {
            Hasher.HashPassword(new User(), password); // keep timing similar for unknown users
            return null;
        }
        var result = Hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash = Hasher.HashPassword(user, password);
        user.LastLoginUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return user;
    }

    public async Task<string?> SetPasswordAsync(string username, string newPassword)
    {
        if (ValidatePassword(newPassword) is { } err) return err;
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
        if (user is null) return $"No user named '{username}'.";
        user.PasswordHash = Hasher.HashPassword(user, newPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // signs out existing sessions
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SetActiveAsync(string username, bool active)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
        if (user is null) return $"No user named '{username}'.";
        user.IsActive = active;
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // signs out existing sessions
        await db.SaveChangesAsync();
        return null;
    }

    public static ClaimsPrincipal CreatePrincipal(User user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.GivenName, user.Label),
            new Claim(StampClaim, user.SecurityStamp),
        ], CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Cookie check on each request: the account must still be active with the same security stamp.</summary>
    public async Task<bool> IsPrincipalValidAsync(ClaimsPrincipal principal)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return false;
        var stamp = principal.FindFirstValue(StampClaim);
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Users.AnyAsync(u => u.Id == id && u.IsActive && u.SecurityStamp == stamp);
    }
}
