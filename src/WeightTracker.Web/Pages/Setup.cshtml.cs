using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

[EnableRateLimiting(LoginModel.RateLimitPolicy)]
public sealed class SetupModel(UserService userService) : PageModel
{
    [BindProperty]
    public string? UserName { get; set; }

    [BindProperty]
    public string? Password { get; set; }

    [BindProperty]
    public string? ConfirmPassword { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        await userService.IsSetupRequiredAsync(cancellationToken) ? Page() : RedirectToPage("/Login");

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await userService.IsSetupRequiredAsync(cancellationToken))
        {
            return RedirectToPage("/Login");
        }

        if (Password != ConfirmPassword)
        {
            ModelState.AddModelError(string.Empty, "The passwords do not match.");
            return Page();
        }

        var result = await userService.CompleteSetupAsync(UserName, Password, cancellationToken);
        if (result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }

        await HttpContext.SignInAsync(UserService.CreatePrincipal(result.User), new AuthenticationProperties { IsPersistent = true });
        return RedirectToPage("/Index");
    }
}
