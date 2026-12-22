using System.Threading.RateLimiting;
using WeightTracker.Web.Models;

namespace WeightTracker.Web.Services;

/// <summary>
/// Limits login attempts per user name, whichever addresses they come from. Names that don't exist are limited
/// the same way, so being limited doesn't reveal that an account exists.
/// </summary>
public sealed class LoginLimiter : IDisposable
{
    public const int MaximumAttempts = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(name =>
        RateLimitPartition.GetFixedWindowLimiter(
            name,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = MaximumAttempts, Window = Window }));

    public bool TryAttempt(string? userName)
    {
        var name = userName?.Trim().ToUpperInvariant() ?? string.Empty;

        // Longer names can't belong to an account, so there's nothing to protect or remember.
        return name.Length > User.MaximumNameLength || _limiter.AttemptAcquire(name).IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
