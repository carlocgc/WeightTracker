using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed record TrackedExercise(string Slug, string Name, PerformedSet Best, WeeklyMax? LastWeek);

public sealed class WorkoutsModel(
    WorkoutService workoutService,
    RoutineService routineService,
    SettingsService settingsService,
    ILocalDateProvider localDateProvider) : PageModel
{
    private const int RecentCount = 30;

    [TempData]
    public string? StatusMessage { get; set; }

    public string Unit { get; private set; } = "kg";

    public IReadOnlyList<Routine> Routines { get; private set; } = [];

    public IReadOnlyList<Workout> Recent { get; private set; } = [];

    public IReadOnlyList<TrackedExercise> Tracked { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        var today = await localDateProvider.GetTodayAsync(cancellationToken);
        Unit = settings.DisplayUnit;
        Routines = await routineService.ListAsync(cancellationToken);
        Recent = await workoutService.ListRecentAsync(RecentCount, cancellationToken);
        Tracked = (await workoutService.GetPerformedSetsAsync(cancellationToken: cancellationToken))
            .Select(sets => (Slug: sets.Key, Progress: new ExerciseProgress(sets, settings.WeekStartsOn)))
            .Select(item => new TrackedExercise(
                item.Slug,
                ExerciseCatalog.Find(item.Slug)?.Name ?? item.Slug,
                item.Progress.Best!,
                item.Progress.PreviousWeeks(today, 1)[0]))
            .OrderBy(item => item.Name)
            .ToList();
    }

    public async Task<IActionResult> OnPostStartAsync(int? routineId, CancellationToken cancellationToken)
    {
        var workout = await workoutService.StartAsync(routineId, cancellationToken);
        return workout is null ? NotFound() : RedirectToPage("/WorkoutLog", new { id = workout.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await workoutService.DeleteAsync(id, cancellationToken))
        {
            return NotFound();
        }

        StatusMessage = "Workout deleted.";
        return RedirectToPage();
    }

    public static string FormatSet(decimal weightKg, int reps, string unit) =>
        weightKg == 0 ? $"{reps} reps" : $"{WeightConversionService.Format(weightKg, unit)} x {reps}";
}
