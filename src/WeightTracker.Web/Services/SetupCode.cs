using System.Security.Cryptography;
using System.Text;

namespace WeightTracker.Web.Services;

/// <summary>Written to the log at startup, so only someone who can read the log can create the admin account.</summary>
public sealed class SetupCode
{
    // Leaves out characters that are easily confused, such as 0 and O.
    public string Value { get; } = RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZ23456789", 12);

    public bool Matches(string? code) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(code?.Trim().ToUpperInvariant() ?? string.Empty),
        Encoding.UTF8.GetBytes(Value));
}
