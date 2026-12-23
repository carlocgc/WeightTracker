using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

public sealed class LogoutModel(UserService userService) : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        // Cookies from before sessions had an id have nothing to end.
        if (User.FindFirstValue(UserService.SessionClaim) is { } sessionId)
        {
            await userService.EndSessionAsync(sessionId);
        }

        await HttpContext.SignOutAsync();
        return RedirectToPage("/Login");
    }
}
