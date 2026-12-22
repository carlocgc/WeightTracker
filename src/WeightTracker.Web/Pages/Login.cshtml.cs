using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

[EnableRateLimiting(RateLimitPolicy)]
public sealed class LoginModel(UserService userService, LoginLimiter loginLimiter) : PageModel
{
    public const string RateLimitPolicy = "login";

    [BindProperty]
    public string? UserName { get; set; }

    [BindProperty]
    public string? Password { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        await userService.IsSetupRequiredAsync(cancellationToken) ? RedirectToPage("/Setup") : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!loginLimiter.TryAttempt(UserName))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ModelState.AddModelError(string.Empty, $"Too many attempts for this user name. Try again in {LoginLimiter.Window.TotalMinutes} minutes.");
            return Page();
        }

        var user = await userService.AuthenticateAsync(UserName, Password, cancellationToken);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "The user name or password is not correct.");
            return Page();
        }

        await HttpContext.SignInAsync(UserService.CreatePrincipal(user), new AuthenticationProperties { IsPersistent = true });
        return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl) : RedirectToPage("/Index");
    }
}
