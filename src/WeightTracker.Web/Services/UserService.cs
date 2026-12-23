using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;

namespace WeightTracker.Web.Services;

public sealed record UserResult(User? User, string? Error)
{
    public static UserResult Failed(string error) => new(null, error);
}

public sealed class UserService(WeightTrackerDbContext db, IClock clock)
{
    public const string AdminRole = "Admin";
    public const string StampClaim = "stamp";
    public const string SessionClaim = "session";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);
    private const string NameTaken = "That user name is already taken.";

    public const int MinimumPasswordLength = 10;
    public const int MaximumPasswordLength = 128;

    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly User NoUser = new() { UserName = string.Empty };
    private static readonly string NoUserHash = Hasher.HashPassword(NoUser, Guid.NewGuid().ToString());

    public Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken = default) =>
        db.Users.AnyAsync(user => user.Id == User.FirstUserId && user.PasswordHash == string.Empty, cancellationToken);

    public async Task<UserResult> CompleteSetupAsync(
        string? userName,
        string? password,
        CancellationToken cancellationToken = default)
    {
        if (await ValidateAsync(userName, password, User.FirstUserId, cancellationToken) is { } error)
        {
            return UserResult.Failed(error);
        }

        var name = userName!.Trim();
        var hash = Hasher.HashPassword(NoUser, password!);
        var stamp = NewStamp();
        var now = clock.UtcNow;

        // One conditional update, so two people racing through setup can't both win.
        var updated = await db.Users
            .Where(user => user.Id == User.FirstUserId && user.PasswordHash == string.Empty)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(user => user.UserName, name)
                    .SetProperty(user => user.PasswordHash, hash)
                    .SetProperty(user => user.SecurityStamp, stamp)
                    .SetProperty(user => user.CreatedAtUtc, now),
                cancellationToken);

        return updated == 0
            ? UserResult.Failed("Setup is already complete.")
            : new UserResult(await db.Users.AsNoTracking().SingleAsync(user => user.Id == User.FirstUserId, cancellationToken), null);
    }

    public async Task<User?> AuthenticateAsync(
        string? userName,
        string? password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password) || password.Length > MaximumPasswordLength)
        {
            return null;
        }

        var name = userName.Trim();
        var user = await db.Users.SingleOrDefaultAsync(
            item => item.UserName == name && item.PasswordHash != string.Empty,
            cancellationToken);

        // Hash even when the name is unknown, so response time doesn't reveal which names exist.
        var result = Hasher.VerifyHashedPassword(user ?? NoUser, user?.PasswordHash ?? NoUserHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public Task<List<User>> ListAsync(CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking().OrderBy(user => user.UserName).ToListAsync(cancellationToken);

    public async Task<UserResult> CreateAsync(
        string? userName,
        string? password,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        if (await ValidateAsync(userName, password, null, cancellationToken) is { } error)
        {
            return UserResult.Failed(error);
        }

        var user = new User
        {
            UserName = userName!.Trim(),
            PasswordHash = Hasher.HashPassword(NoUser, password!),
            SecurityStamp = NewStamp(),
            IsAdmin = isAdmin,
            CreatedAtUtc = clock.UtcNow,
        };
        db.Users.Add(user);
        db.AppSettings.Add(new AppSettings { User = user });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            // Someone else, or a double click, took the name after it was checked.
            return UserResult.Failed(NameTaken);
        }

        return new UserResult(user, null);
    }

    /// <summary>Sets a new password and ends the user's existing sessions.</summary>
    public async Task<UserResult> SetPasswordAsync(
        int userId,
        string? newPassword,
        CancellationToken cancellationToken = default)
    {
        if (ValidatePassword(newPassword) is { } error)
        {
            return UserResult.Failed(error);
        }

        var user = await db.Users.FindAsync([userId], cancellationToken);
        if (user is null)
        {
            return UserResult.Failed("That user no longer exists.");
        }

        user.PasswordHash = Hasher.HashPassword(user, newPassword!);
        user.SecurityStamp = NewStamp();
        await db.SaveChangesAsync(cancellationToken);

        return new UserResult(user, null);
    }

    public async Task<UserResult> ChangePasswordAsync(
        int userId,
        string? currentPassword,
        string? newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FindAsync([userId], cancellationToken);
        if (user is null
            || Hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword ?? string.Empty) == PasswordVerificationResult.Failed)
        {
            return UserResult.Failed("Your current password is not correct.");
        }

        return await SetPasswordAsync(userId, newPassword, cancellationToken);
    }

    /// <summary>
    /// Deletes the user and, by cascade, everything they recorded. The first user can't be deleted, so an admin
    /// always remains even if two admins delete each other at once.
    /// </summary>
    public async Task<bool> DeleteAsync(int userId, CancellationToken cancellationToken = default) =>
        await db.Users.Where(user => user.Id == userId && user.Id != User.FirstUserId).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task<bool> IsSessionValidAsync(
        int userId,
        string? stamp,
        string? sessionId,
        CancellationToken cancellationToken = default) =>
        db.Users.AnyAsync(
            user => user.Id == userId
                && user.SecurityStamp == stamp
                && user.PasswordHash != string.Empty
                && !db.EndedSessions.Any(session => session.Id == sessionId),
            cancellationToken);

    /// <summary>Stops a logged-out cookie from working, wherever a copy of it is. Other devices stay logged in.</summary>
    public async Task EndSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        await db.EndedSessions.Where(session => session.ExpiresAtUtc < now).ExecuteDeleteAsync(cancellationToken);
        if (!await db.EndedSessions.AnyAsync(session => session.Id == sessionId, cancellationToken))
        {
            db.EndedSessions.Add(new EndedSession { Id = sessionId, ExpiresAtUtc = now + SessionLifetime });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public static ClaimsPrincipal CreatePrincipal(User user)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(StampClaim, user.SecurityStamp),
                new Claim(SessionClaim, Guid.NewGuid().ToString("N")),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);
        if (user.IsAdmin)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, AdminRole));
        }

        return new ClaimsPrincipal(identity);
    }

    private async Task<string?> ValidateAsync(
        string? userName,
        string? password,
        int? existingUserId,
        CancellationToken cancellationToken)
    {
        var name = userName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > User.MaximumNameLength)
        {
            return $"Enter a user name of up to {User.MaximumNameLength} characters.";
        }

        if (ValidatePassword(password) is { } passwordError)
        {
            return passwordError;
        }

        return await db.Users.AnyAsync(user => user.UserName == name && user.Id != existingUserId, cancellationToken)
            ? NameTaken
            : null;
    }

    private static string? ValidatePassword(string? password) =>
        password is null || password.Length is < MinimumPasswordLength or > MaximumPasswordLength
            ? $"Use a password of {MinimumPasswordLength} to {MaximumPasswordLength} characters."
            : null;

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
