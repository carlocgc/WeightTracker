using WeightTracker.Web.Services;

namespace WeightTracker.Web.Workouts;

public sealed record PerformedSet(
    int WorkoutId,
    DateOnly Date,
    string ExerciseSlug,
    int SetNumber,
    decimal WeightKg,
    int Reps,
    decimal? Minutes = null,
    decimal? DistanceKm = null,
    int? Calories = null);

/// <param name="Reps">The most reps done at that week's top weight.</param>
public sealed record WeeklyMax(DateOnly WeekStart, decimal WeightKg, int Reps, decimal OneRepMaxKg);

/// <summary>Progress for one exercise, built from finished sets only.</summary>
public sealed class ExerciseProgress(IEnumerable<PerformedSet> sets, DayOfWeek weekStartsOn)
{
    // Rep-based estimates get unreliable for long sets.
    private const int MaximumEstimateReps = 12;

    private readonly List<PerformedSet> _sets = sets
        .OrderBy(set => set.Date).ThenBy(set => set.WorkoutId).ThenBy(set => set.SetNumber)
        .ToList();

    public bool HasSets => _sets.Count > 0;

    public PerformedSet? Best => _sets.OrderByDescending(set => set.WeightKg).ThenByDescending(set => set.Reps).ThenBy(set => set.Date).FirstOrDefault();

    public decimal BestOneRepMaxKg => _sets.Select(OneRepMax).DefaultIfEmpty().Max();

    public IReadOnlyList<PerformedSet> LastSession =>
        HasSets ? _sets.Where(set => set.WorkoutId == _sets[^1].WorkoutId).ToList() : [];

    /// <summary>The sets of each workout, newest workout first.</summary>
    public IEnumerable<IGrouping<int, PerformedSet>> Sessions => _sets.GroupBy(set => set.WorkoutId).Reverse();

    /// <summary>
    /// The latest sessions that set a record, newest first, each shown by its heaviest record set.
    /// A record is a set that no earlier session matched for both weight and reps.
    /// </summary>
    public IReadOnlyList<PerformedSet> PersonalBests(int count)
    {
        var records = new List<PerformedSet>();
        var sessionBests = new List<PerformedSet>();
        foreach (var session in _sets.GroupBy(set => set.WorkoutId))
        {
            var broken = session
                .Where(set => !records.Any(record => record.WeightKg >= set.WeightKg && record.Reps >= set.Reps))
                .ToList();
            if (broken.Count > 0)
            {
                records.AddRange(broken);
                sessionBests.Add(broken.OrderByDescending(set => set.WeightKg).ThenByDescending(set => set.Reps).First());
            }
        }

        return sessionBests.AsEnumerable().Reverse().Take(count).ToList();
    }

    /// <summary>Weeks with at least one finished set, oldest first.</summary>
    public IReadOnlyList<WeeklyMax> Weeks => _sets
        .GroupBy(set => MetricsService.StartOfWeek(set.Date, weekStartsOn))
        .OrderBy(week => week.Key)
        .Select(week =>
        {
            var top = week.OrderByDescending(set => set.WeightKg).ThenByDescending(set => set.Reps).First();
            return new WeeklyMax(week.Key, top.WeightKg, top.Reps, week.Max(OneRepMax));
        })
        .ToList();

    /// <summary>The weeks before the one containing <paramref name="date"/>, newest first. Weeks without the exercise are null.</summary>
    public IReadOnlyList<WeeklyMax?> PreviousWeeks(DateOnly date, int count)
    {
        var weeks = Weeks.ToDictionary(week => week.WeekStart);
        var currentWeek = MetricsService.StartOfWeek(date, weekStartsOn);
        return Enumerable.Range(1, count)
            .Select(weeksAgo => weeks.GetValueOrDefault(currentWeek.AddDays(-7 * weeksAgo)))
            .ToList();
    }

    /// <summary>Epley estimate. A single rep is its own maximum.</summary>
    public static decimal OneRepMax(PerformedSet set) => set.Reps switch
    {
        1 => set.WeightKg,
        > MaximumEstimateReps => 0,
        _ => decimal.Round(set.WeightKg * (1 + set.Reps / 30m), 3)
    };
}
