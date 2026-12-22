using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;

namespace WeightTracker.Tests;

public sealed class FixedCurrentUser(int userId) : ICurrentUser
{
    public int UserId => userId;
}

public static class TestSignIn
{
    private const string SchemeName = "Test";

    /// <summary>Signs every request in as the seeded admin, for tests that aren't about accounts.</summary>
    public static void SignInAsFirstUser(this IServiceCollection services)
    {
        services.RemoveAll<ICurrentUser>();
        services.AddSingleton<ICurrentUser>(new FixedCurrentUser(User.FirstUserId));
        services.AddAuthentication(SchemeName).AddScheme<AuthenticationSchemeOptions, Handler>(SchemeName, null);
    }

    private sealed class Handler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var principal = UserService.CreatePrincipal(new User { Id = User.FirstUserId, UserName = "admin", IsAdmin = true });
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }
}
