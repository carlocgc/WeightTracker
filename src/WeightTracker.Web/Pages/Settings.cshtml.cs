using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

public sealed class SettingsModel(
    SettingsService settingsService,
    UserService userService,
    ICurrentUser currentUser) : PageModel
{
    [TempData]
    public string? StatusMessage { get; set; }

    [BindProperty]
    public string DisplayUnit { get; set; } = "kg";

    [BindProperty]
    [Range((double)SettingsService.MinimumHeightCm, SettingsService.MaximumHeightCm)]
    public decimal? HeightCm { get; set; }

    [BindProperty]
    public DayOfWeek WeekStartsOn { get; set; }

    [BindProperty]
    public string TimeZoneId { get; set; } = string.Empty;

    [BindProperty]
    public string? CurrentPassword { get; set; }

    [BindProperty]
    public string? NewPassword { get; set; }

    [BindProperty]
    public string? ConfirmPassword { get; set; }

    public IReadOnlyList<SelectListItem> TimeZones { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (ModelState.IsValid && Enum.IsDefined(WeekStartsOn))
        {
            var settings = await settingsService.GetAsync(cancellationToken);
            try
            {
                await settingsService.UpdateAsync(
                    DisplayUnit,
                    settings.GoalWeightKg,
                    WeekStartsOn,
                    TimeZoneId,
                    settings.Theme,
                    cancellationToken);
                await settingsService.SetHeightAsync(HeightCm, cancellationToken);
                StatusMessage = "Settings saved.";
                return RedirectToPage();
            }
            catch (Exception exception) when (exception is ArgumentException or TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Falls through to the shared message.
            }
        }

        ModelState.Clear();
        ModelState.AddModelError(string.Empty, $"Choose a unit, week start and time zone from the lists, and a height from {SettingsService.MinimumHeightCm} to {SettingsService.MaximumHeightCm} cm.");
        await LoadAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostPasswordAsync(CancellationToken cancellationToken)
    {
        ModelState.Clear();
        var result = NewPassword == ConfirmPassword
            ? await userService.ChangePasswordAsync(currentUser.UserId, CurrentPassword, NewPassword, cancellationToken)
            : UserResult.Failed("The new passwords do not match.");
        if (result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadAsync(cancellationToken);
            return Page();
        }

        // The change ended every session, so give this browser a new one.
        await HttpContext.SignInAsync(UserService.CreatePrincipal(result.User), new AuthenticationProperties { IsPersistent = true });
        StatusMessage = "Password changed. Other devices have been logged out.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        DisplayUnit = settings.DisplayUnit;
        HeightCm = settings.HeightCm;
        WeekStartsOn = settings.WeekStartsOn;
        TimeZoneId = settings.TimeZoneId;
        TimeZones = TimeZoneInfo.GetSystemTimeZones()
            .Select(zone => zone.Id)
            .Append(settings.TimeZoneId)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .Select(id => new SelectListItem(id, id))
            .ToList();
    }
}
