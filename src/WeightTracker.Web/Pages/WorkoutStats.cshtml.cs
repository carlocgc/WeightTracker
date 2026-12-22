using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class WorkoutStatsModel(
    SettingsService settingsService,
    WorkoutService workoutService,
    ILocalDateProvider localDateProvider) : PageModel
{
    public const int ShownBests = 8;
    private const int DefaultDays = 30;

    public static IReadOnlyList<(int Days, string Label)> Periods { get; } =
        [(7, "1 week"), (30, "30 days"), (90, "90 days"), (365, "1 year")];

    [BindProperty(SupportsGet = true)]
    public int Days { get; set; } = DefaultDays;

    public string Unit { get; private set; } = "kg";

    public WorkoutStats Stats { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        if (Periods.All(period => period.Days != Days))
        {
            Days = DefaultDays;
        }

        var settings = await settingsService.GetAsync(cancellationToken);
        Unit = settings.DisplayUnit;
        var sets = await workoutService.GetPerformedSetsAsync(cancellationToken: cancellationToken);
        Stats = new WorkoutStats(
            sets.SelectMany(group => group).ToList(),
            await localDateProvider.GetTodayAsync(cancellationToken),
            Days,
            settings.WeekStartsOn);
    }

    public decimal ToUnit(decimal valueKg) => valueKg == 0 ? 0 : WeightConversionService.FromKilograms(valueKg, Unit);

    public string FormatVolume(decimal valueKg) => $"{ToUnit(valueKg).ToString("N0", CultureInfo.InvariantCulture)} {Unit}";

    /// <summary>How this period compares with the one before, or null when there is nothing to compare with.</summary>
    public string? Compare(Func<TrainingTotals, decimal> measure, Func<decimal, string> format)
    {
        if (Stats.Previous is null)
        {
            return null;
        }

        var change = measure(Stats.Current) - measure(Stats.Previous);
        return change == 0
            ? $"Same as the {Days} days before"
            : $"{format(Math.Abs(change))} {(change > 0 ? "more" : "less")} than the {Days} days before";
    }

    public static string LevelName(MuscleLevel level) => level switch
    {
        MuscleLevel.Good => "Good",
        MuscleLevel.Medium => "Some",
        _ => "Neglected",
    };

    public static string LevelClass(MuscleLevel level) => $"level-{level.ToString().ToLowerInvariant()}";

    public string RenderFigure(string label, IReadOnlyList<(string Muscle, string Path)> shapes)
    {
        var loads = Stats.Muscles.ToDictionary(load => load.Muscle);
        return MuscleFigure.Render(label, shapes, muscle => (
            LevelClass(loads[muscle].Level),
            $"{muscle}: {FormatSets(loads[muscle].SetsPerWeek)} sets a week"));
    }

    public static string FormatSets(decimal sets) => sets.ToString("0.#", CultureInfo.InvariantCulture);
}
