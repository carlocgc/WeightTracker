using WeightTracker.Web.Services;

namespace WeightTracker.Web.Workouts;

/// <param name="VolumeKg">Weight times reps. Bodyweight exercises count added weight only, and timed ones nothing.</param>
/// <param name="Sets">Strength sets. Cardio is counted in minutes instead.</param>
public sealed record TrainingTotals(int Workouts, int Sets, decimal VolumeKg, decimal CardioMinutes);

public sealed record TrainingWeek(DateOnly Start, int Sets, decimal VolumeKg);

public enum MuscleLevel
{
    Low,
    Medium,
    Good,
}

public sealed record MuscleLoad(string Muscle, decimal SetsPerWeek, MuscleLevel Level);

/// <summary>Training over the last <c>days</c> days up to today, built from finished sets only.</summary>
public sealed class WorkoutStats
{
    public const int MediumSetsPerWeek = 5;
    public const int GoodSetsPerWeek = 10;
    private const int MinimumChartWeeks = 12;

    public WorkoutStats(IReadOnlyList<PerformedSet> sets, DateOnly today, int days, DayOfWeek weekStartsOn)
    {
        var start = today.AddDays(1 - days);
        var past = sets.Where(set => set.Date <= today).ToList();
        var current = past.Where(set => set.Date >= start).ToList();
        HasSets = past.Count > 0;
        Current = Totals(current);
        if (!HasSets)
        {
            return;
        }

        var first = past.Min(set => set.Date);
        if (first < start)
        {
            Previous = Totals(past.Where(set => set.Date < start && set.Date >= start.AddDays(-days)));
        }

        // Someone who started three weeks ago is averaged over three weeks, not the whole period.
        var weeks = Math.Max(7, Math.Min(days, today.DayNumber - first.DayNumber + 1)) / 7m;
        WorkoutsPerWeek = Current.Workouts / weeks;
        Muscles = MuscleLoads(current, weeks);
        Weeks = ChartWeeks(past, today, days, weekStartsOn);
        WeekStreak = Streak(past.Select(set => MetricsService.StartOfWeek(set.Date, weekStartsOn)).ToHashSet(), MetricsService.StartOfWeek(today, weekStartsOn));

        // The first session of an exercise beats nothing, so it isn't a new best.
        Bests = past
            .Where(set => ExerciseCatalog.Find(set.ExerciseSlug) is { IsCardio: false })
            .GroupBy(set => set.ExerciseSlug)
            .SelectMany(group => new ExerciseProgress(group, weekStartsOn).PersonalBests(int.MaxValue).SkipLast(1))
            .Where(best => best.Date >= start)
            .OrderByDescending(best => best.Date)
            .ThenBy(best => best.ExerciseSlug)
            .ToList();
    }

    public bool HasSets { get; }

    public TrainingTotals Current { get; }

    /// <summary>The same number of days before this period. Null when there was no training before it.</summary>
    public TrainingTotals? Previous { get; }

    public decimal WorkoutsPerWeek { get; }

    /// <summary>Weeks in a row with a workout. This week only counts once it has one, and doesn't break the streak until it ends.</summary>
    public int WeekStreak { get; }

    /// <summary>Every muscle from least to most trained.</summary>
    public IReadOnlyList<MuscleLoad> Muscles { get; } = [];

    /// <summary>Oldest first, including weeks without training.</summary>
    public IReadOnlyList<TrainingWeek> Weeks { get; } = [];

    /// <summary>Newest first.</summary>
    public IReadOnlyList<PerformedSet> Bests { get; } = [];

    private static bool IsStrength(PerformedSet set) => ExerciseCatalog.Find(set.ExerciseSlug)?.IsCardio != true;

    private static decimal Volume(PerformedSet set) =>
        ExerciseCatalog.Find(set.ExerciseSlug) is { IsCardio: false, IsTimed: false } ? set.WeightKg * set.Reps : 0;

    private static TrainingTotals Totals(IEnumerable<PerformedSet> source)
    {
        var sets = source.ToList();
        return new TrainingTotals(
            sets.DistinctBy(set => set.WorkoutId).Count(),
            sets.Count(IsStrength),
            sets.Sum(Volume),
            sets.Where(set => !IsStrength(set)).Sum(set => set.Minutes ?? 0));
    }

    private static IReadOnlyList<MuscleLoad> MuscleLoads(IEnumerable<PerformedSet> sets, decimal weeks)
    {
        var totals = sets
            .SelectMany(set => MuscleMap.For(set.ExerciseSlug))
            .GroupBy(item => item.Muscle)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Share));
        return MuscleMap.Muscles
            .Select(muscle =>
            {
                // Rounded first, so the level always agrees with the number shown.
                var perWeek = decimal.Round(totals.GetValueOrDefault(muscle) / weeks, 1);
                return new MuscleLoad(muscle, perWeek, perWeek switch
                {
                    >= GoodSetsPerWeek => MuscleLevel.Good,
                    >= MediumSetsPerWeek => MuscleLevel.Medium,
                    _ => MuscleLevel.Low,
                });
            })
            .OrderBy(load => load.SetsPerWeek)
            .ToList();
    }

    private static IReadOnlyList<TrainingWeek> ChartWeeks(IEnumerable<PerformedSet> sets, DateOnly today, int days, DayOfWeek weekStartsOn)
    {
        var byWeek = sets.Where(IsStrength).ToLookup(set => MetricsService.StartOfWeek(set.Date, weekStartsOn));
        var thisWeek = MetricsService.StartOfWeek(today, weekStartsOn);
        var count = Math.Max(MinimumChartWeeks, (days + 6) / 7);
        return Enumerable.Range(0, count)
            .Select(index => thisWeek.AddDays(-7 * (count - 1 - index)))
            .Select(week => new TrainingWeek(week, byWeek[week].Count(), byWeek[week].Sum(Volume)))
            .ToList();
    }

    private static int Streak(HashSet<DateOnly> weeks, DateOnly thisWeek)
    {
        var week = weeks.Contains(thisWeek) ? thisWeek : thisWeek.AddDays(-7);
        var streak = 0;
        while (weeks.Contains(week))
        {
            streak++;
            week = week.AddDays(-7);
        }

        return streak;
    }
}
