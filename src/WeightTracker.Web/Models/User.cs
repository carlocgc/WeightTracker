namespace WeightTracker.Web.Models;

public sealed class User
{
    /// <summary>Seeded without a password. It owns all data recorded before accounts existed.</summary>
    public const int FirstUserId = 1;

    public const int MaximumNameLength = 50;

    public int Id { get; set; }

    public required string UserName { get; set; }

    /// <summary>Empty means the account can't sign in yet.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Copied into the sign-in cookie. Changing it ends every existing session.</summary>
    public string SecurityStamp { get; set; } = string.Empty;

    public bool IsAdmin { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

public interface IUserOwned
{
    int UserId { get; set; }
}
