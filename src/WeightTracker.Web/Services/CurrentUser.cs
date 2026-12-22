using System.Security.Claims;

namespace WeightTracker.Web.Services;

public interface ICurrentUser
{
    /// <summary>Zero when nobody is signed in, which matches no user's data.</summary>
    int UserId { get; }
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public int UserId =>
        int.TryParse(accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0;
}
