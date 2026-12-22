using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

// Without JavaScript the whole workout is posted, four fields a set, which can pass the default limit of 1024.
[RequestFormLimits(ValueCountLimit = 4096)]
public sealed class WorkoutLogModel(
    WorkoutService workoutService,
    SettingsService settingsService,
    ILocalDateProvider localDateProvider) : PageModel
{
    public const int PersonalBestCount = 3;
    public const int RecentCardioCount = 3;

    [BindProperty(SupportsGet = true)]
    public int Id { get; set; }

    /// <summary>Null when the page didn't send it, which leaves the date alone.</summary>
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public List<SetInput> Sets { get; set; } = [];

    public Workout Workout { get; private set; } = null!;

    public string Unit { get; private set; } = "kg";

    public DateOnly Today { get; private set; }

    /// <summary>What one tap of a weight button adds: the smallest pair of common plates.</summary>
    public string WeightStep => Unit == "lb" ? "5" : "2.5";

    public IReadOnlyDictionary<string, ExerciseProgress> Progress { get; private set; } =
        new Dictionary<string, ExerciseProgress>();

    public IReadOnlyDictionary<string, CardioProgress> Cardio { get; private set; } =
        new Dictionary<string, CardioProgress>();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) => await ShowAsync(cancellationToken);

    /// <summary>Called by the page after each change, so a closed tab or flat battery loses nothing.</summary>
    public async Task<IActionResult> OnPostAutosaveAsync()
    {
        // Not the request's token: closing the page must not cancel its last save.
        var error = await SaveAsync(CancellationToken.None);
        return error is null ? new OkResult() : BadRequest(error);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (await SaveAsync(cancellationToken) is { } error)
        {
            return await ShowErrorAsync(error, cancellationToken);
        }

        return RedirectToPage("/Workouts");
    }

    /// <summary>Reloads the page, because PBs and last time depend on the date.</summary>
    public async Task<IActionResult> OnPostDateAsync(CancellationToken cancellationToken)
    {
        if (await SaveAsync(cancellationToken) is { } error)
        {
            return await ShowErrorAsync(error, cancellationToken);
        }

        return RedirectToPage(new { id = Id });
    }

    public async Task<IActionResult> OnPostAddAsync(string? slug, CancellationToken cancellationToken)
    {
        if (await SaveAsync(cancellationToken) is { } error)
        {
            return await ShowErrorAsync(error, cancellationToken);
        }

        if (!await workoutService.AddAsync(Id, slug, cancellationToken))
        {
            return await ShowErrorAsync("Choose an exercise from the list.", cancellationToken);
        }

        return RedirectToPage(null, null, new { id = Id }, slug);
    }

    public async Task<IActionResult> OnPostRemoveAsync(int setId, CancellationToken cancellationToken)
    {
        // Without JavaScript the other sets are posted too, so keep their changes.
        Sets.RemoveAll(input => input.Id == setId);
        if (await SaveAsync(cancellationToken) is { } error)
        {
            return await ShowErrorAsync(error, cancellationToken);
        }

        var slug = await workoutService.RemoveSetAsync(Id, setId, cancellationToken);
        return RedirectToPage(null, null, new { id = Id }, slug);
    }

    public decimal? ToUnit(decimal? weightKg) => weightKg is > 0
        ? decimal.Round(WeightConversionService.FromKilograms(weightKg.Value, Unit), 2)
        : weightKg;

    private async Task<string?> SaveAsync(CancellationToken cancellationToken) => ModelState.IsValid
        ? await workoutService.SaveAsync(Id, Date, Sets, cancellationToken)
        : "Enter plain numbers and a valid date.";

    private async Task<IActionResult> ShowErrorAsync(string error, CancellationToken cancellationToken)
    {
        ModelState.Clear();
        ModelState.AddModelError(string.Empty, error);
        return await ShowAsync(cancellationToken);
    }

    private async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        var workout = await workoutService.GetAsync(Id, cancellationToken);
        if (workout is null)
        {
            return NotFound();
        }

        var settings = await settingsService.GetAsync(cancellationToken);
        Workout = workout;
        Unit = settings.DisplayUnit;
        Today = await localDateProvider.GetTodayAsync(cancellationToken);

        var slugs = workout.Sets.Select(set => set.ExerciseSlug).Distinct().ToList();
        var history = await workoutService.GetPerformedSetsAsync(slugs, workout, cancellationToken);
        Progress = slugs.ToDictionary(slug => slug, slug => new ExerciseProgress(history[slug], settings.WeekStartsOn));
        Cardio = slugs.Where(slug => ExerciseCatalog.Find(slug)?.IsCardio == true)
            .ToDictionary(slug => slug, slug => new CardioProgress(history[slug], settings.WeekStartsOn));

        // After a rejected save, show what was typed rather than what is stored.
        var typed = Sets.DistinctBy(input => input.Id).ToDictionary(input => input.Id);
        Sets = workout.Sets
            .Select(set => typed.GetValueOrDefault(set.Id)
                ?? new SetInput
                {
                    Id = set.Id,
                    Weight = ToUnit(set.WeightKg),
                    Reps = set.Reps,
                    Minutes = set.Minutes,
                    Distance = set.DistanceKm is { } distance ? decimal.Round(CardioFormat.FromKilometres(distance, Unit), 2) : null,
                    Calories = set.Calories,
                    Done = set.IsDone,
                })
            .ToList();
        return Page();
    }
}
