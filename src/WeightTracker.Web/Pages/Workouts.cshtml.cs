using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed record TrackedExercise(string Slug, string Name, string LastWeek, string Best);

public sealed class WorkoutsModel(
    WorkoutService workoutService,
    RoutineService routineService,
    SettingsService settingsService,
    ILocalDateProvider localDateProvider) : PageModel
{
    private const int RecentCount = 30;
    private const int MaximumCount = 10000;

    /// <summary>How many workouts to list. Show older raises it.</summary>
    [BindProperty(SupportsGet = true)]
    public int Show { get; set; }

    /// <summary>What Show older asks for, or null when every workout is listed.</summary>
    public int? ShowNext { get; private set; }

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
        Routines = (await routineService.ListAsync(cancellationToken)).Where(routine => routine.IsActive).ToList();
        var count = Math.Clamp(Show, RecentCount, MaximumCount);
        var recent = await workoutService.ListRecentAsync(count + 1, cancellationToken);
        Recent = recent.Take(count).ToList();
        ShowNext = recent.Count > count ? count + RecentCount : null;
        Tracked = (await workoutService.GetPerformedSetsAsync(cancellationToken: cancellationToken))
            .Select(sets => Track(sets, today, settings.WeekStartsOn))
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
        return RedirectToPage(new { show = Show > RecentCount ? Show : (int?)null });
    }

    private TrackedExercise Track(IGrouping<string, PerformedSet> sets, DateOnly today, DayOfWeek weekStartsOn)
    {
        var exercise = ExerciseCatalog.Find(sets.Key);
        var name = exercise?.Name ?? sets.Key;
        if (exercise?.IsCardio == true)
        {
            var cardio = new CardioProgress(sets, weekStartsOn);
            var weekStart = MetricsService.StartOfWeek(today, weekStartsOn).AddDays(-7);
            var total = cardio.Weeks.SingleOrDefault(week => week.Date == weekStart);
            return new TrackedExercise(
                sets.Key,
                name,
                total is null ? "none" : CardioFormat.Minutes(total.Minutes),
                CardioFormat.Minutes(cardio.Sessions.Max(session => session.Minutes)));
        }

        var progress = new ExerciseProgress(sets, weekStartsOn);
        var lastWeek = progress.PreviousWeeks(today, 1)[0];
        return new TrackedExercise(
            sets.Key,
            name,
            lastWeek is null ? "none" : FormatSet(lastWeek.WeightKg, lastWeek.Reps, Unit, exercise),
            FormatSet(progress.Best!.WeightKg, progress.Best.Reps, Unit, exercise));
    }

    public static string FormatSet(decimal weightKg, int reps, string unit, Exercise? exercise)
    {
        var isTimed = exercise?.IsTimed == true;
        return weightKg == 0
            ? $"{reps} {(isTimed ? "sec" : "reps")}"
            : $"{WeightConversionService.Format(weightKg, unit)} {(isTimed ? $"for {reps} sec" : $"x {reps}")}";
    }
}
