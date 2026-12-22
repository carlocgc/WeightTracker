using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class ProgressModel(WorkoutService workoutService, SettingsService settingsService) : PageModel
{
    public Exercise Exercise { get; private set; } = null!;

    public ExerciseProgress Progress { get; private set; } = null!;

    public string Unit { get; private set; } = "kg";

    /// <summary>With no added weight there is nothing to plot but reps.</summary>
    public bool ShowReps => Progress.Best?.WeightKg == 0;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        if (ExerciseCatalog.Find(slug) is not { } exercise)
        {
            return NotFound();
        }

        var settings = await settingsService.GetAsync(cancellationToken);
        Exercise = exercise;
        Unit = settings.DisplayUnit;
        Progress = new ExerciseProgress(
            (await workoutService.GetPerformedSetsAsync([slug], cancellationToken: cancellationToken))[slug],
            settings.WeekStartsOn);
        return Page();
    }

    public decimal ToUnit(decimal weightKg) =>
        weightKg == 0 ? 0 : WeightConversionService.FromKilograms(weightKg, Unit);

    public string FormatOneRepMax(decimal weightKg) =>
        weightKg == 0 ? "-" : $"{WeightConversionService.FromKilograms(weightKg, Unit):0.0} {Unit}";
}
