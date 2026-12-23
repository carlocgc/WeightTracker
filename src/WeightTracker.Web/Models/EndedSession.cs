namespace WeightTracker.Web.Models;

/// <summary>A session that was logged out before its cookie expired.</summary>
public sealed class EndedSession
{
    public required string Id { get; set; }

    /// <summary>When its cookie stops working anyway, so this row can go.</summary>
    public DateTime ExpiresAtUtc { get; set; }
}
