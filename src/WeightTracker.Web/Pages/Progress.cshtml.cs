using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class ProgressModel(WorkoutService workoutService, SettingsService settingsService) : PageModel
{
    /// <summary>The workout the user came from, if any.</summary>
    [BindProperty(SupportsGet = true)]
    public int? WorkoutId { get; set; }

    public Exercise Exercise { get; private set; } = null!;

    public ExerciseProgress Progress { get; private set; } = null!;

    /// <summary>Set only for cardio exercises.</summary>
    public CardioProgress? Cardio { get; private set; }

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
        var sets = (await workoutService.GetPerformedSetsAsync([slug], cancellationToken: cancellationToken))[slug];
        Progress = new ExerciseProgress(sets, settings.WeekStartsOn);
        Cardio = exercise.IsCardio ? new CardioProgress(sets, settings.WeekStartsOn) : null;
        return Page();
    }

    public string DescribeSession(IEnumerable<PerformedSet> sets) => Exercise.IsCardio
        ? CardioFormat.Describe(new CardioProgress(sets, DayOfWeek.Monday).Sessions[0], Unit)
        : string.Join(", ", sets.Select(set => WorkoutsModel.FormatSet(set.WeightKg, set.Reps, Unit, Exercise)));

    public decimal ToUnit(decimal weightKg) =>
        weightKg == 0 ? 0 : WeightConversionService.FromKilograms(weightKg, Unit);

    public string FormatOneRepMax(decimal weightKg) =>
        weightKg == 0 ? "-" : $"{WeightConversionService.FromKilograms(weightKg, Unit):0.0} {Unit}";
}
