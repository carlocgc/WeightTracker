using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

public sealed class UsersModel(UserService userService, ICurrentUser currentUser) : PageModel
{
    [TempData]
    public string? StatusMessage { get; set; }

    [BindProperty]
    public string? UserName { get; set; }

    [BindProperty]
    public string? Password { get; set; }

    [BindProperty]
    public bool IsAdmin { get; set; }

    public IReadOnlyList<User> Users { get; private set; } = [];

    public int CurrentUserId => currentUser.UserId;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Users = await userService.ListAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        var result = await userService.CreateAsync(UserName, Password, IsAdmin, cancellationToken);
        return await FinishAsync(result, $"Added {result.User?.UserName}.", cancellationToken);
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(int id, CancellationToken cancellationToken)
    {
        if (id == CurrentUserId)
        {
            return BadRequest();
        }

        var result = await userService.SetPasswordAsync(id, Password, cancellationToken);
        return await FinishAsync(result, $"Changed the password for {result.User?.UserName}.", cancellationToken);
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        // Blocking self-deletion also guarantees that an admin always remains.
        if (id == CurrentUserId)
        {
            return BadRequest();
        }

        StatusMessage = await userService.DeleteAsync(id, cancellationToken) ? "User deleted." : "That user no longer exists.";
        return RedirectToPage();
    }

    private async Task<IActionResult> FinishAsync(UserResult result, string message, CancellationToken cancellationToken)
    {
        if (result.Error is null)
        {
            StatusMessage = message;
            return RedirectToPage();
        }

        ModelState.AddModelError(string.Empty, result.Error);
        Users = await userService.ListAsync(cancellationToken);
        return Page();
    }
}
