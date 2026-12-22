using WeightTracker.Web.Services;

namespace WeightTracker.Web.Workouts;

/// <summary>Totals for one exercise over a workout or a week. Distance and calories are null when never entered.</summary>
/// <param name="SpeedKmh">Average over the sets that have a distance.</param>
public sealed record CardioTotal(DateOnly Date, decimal Minutes, decimal? DistanceKm, int? Calories, decimal? SpeedKmh);

/// <summary>Progress for one cardio exercise, built from finished sets only.</summary>
public sealed class CardioProgress(IEnumerable<PerformedSet> sets, DayOfWeek weekStartsOn)
{
    private readonly List<PerformedSet> _sets = sets.OrderBy(set => set.Date).ThenBy(set => set.WorkoutId).ToList();

    /// <summary>One per workout, oldest first.</summary>
    public IReadOnlyList<CardioTotal> Sessions =>
        _sets.GroupBy(set => set.WorkoutId).Select(session => Total(session.First().Date, session)).ToList();

    /// <summary>Weeks with at least one finished set, oldest first.</summary>
    public IReadOnlyList<CardioTotal> Weeks => _sets
        .GroupBy(set => MetricsService.StartOfWeek(set.Date, weekStartsOn))
        .Select(week => Total(week.Key, week))
        .ToList();

    /// <summary>The best session for each measure that has been entered.</summary>
    public IReadOnlyList<(string Name, CardioTotal Session, string Value)> Bests(string unit)
    {
        var sessions = Sessions;
        var bests = new List<(string, CardioTotal, string)>();
        void Add(string name, Func<CardioTotal, decimal?> measure, Func<CardioTotal, string> format)
        {
            if (sessions.Where(session => measure(session) > 0).MaxBy(measure) is { } best)
            {
                bests.Add((name, best, format(best)));
            }
        }

        Add("Longest", session => session.Minutes, session => CardioFormat.Minutes(session.Minutes));
        Add("Farthest", session => session.DistanceKm, session => CardioFormat.Distance(session.DistanceKm!.Value, unit));
        Add("Fastest", session => session.SpeedKmh, session => CardioFormat.Speed(session.SpeedKmh!.Value, unit));
        Add("Most calories", session => session.Calories, session => $"{session.Calories} cal");
        return bests;
    }

    private static CardioTotal Total(DateOnly date, IEnumerable<PerformedSet> group)
    {
        var sets = group.ToList();
        var measured = sets.Where(set => set.DistanceKm > 0 && set.Minutes > 0).ToList();
        return new CardioTotal(
            date,
            sets.Sum(set => set.Minutes ?? 0),
            sets.Any(set => set.DistanceKm.HasValue) ? sets.Sum(set => set.DistanceKm) : null,
            sets.Any(set => set.Calories.HasValue) ? sets.Sum(set => set.Calories) : null,
            measured.Count == 0 ? null : measured.Sum(set => set.DistanceKm) / measured.Sum(set => set.Minutes) * 60);
    }
}

/// <summary>Distances are stored in km and shown in miles to people who use pounds.</summary>
public static class CardioFormat
{
    private const decimal KilometresPerMile = 1.609344m;

    public static string DistanceUnit(string weightUnit) => weightUnit == "lb" ? "mi" : "km";

    public static decimal ToKilometres(decimal distance, string weightUnit) =>
        weightUnit == "lb" ? distance * KilometresPerMile : distance;

    public static decimal FromKilometres(decimal kilometres, string weightUnit) =>
        weightUnit == "lb" ? kilometres / KilometresPerMile : kilometres;

    public static string Minutes(decimal minutes) => $"{minutes:0.##} min";

    public static string Distance(decimal kilometres, string weightUnit) =>
        $"{FromKilometres(kilometres, weightUnit):0.##} {DistanceUnit(weightUnit)}";

    public static string Speed(decimal kilometresPerHour, string weightUnit) =>
        $"{FromKilometres(kilometresPerHour, weightUnit):0.0} {(weightUnit == "lb" ? "mph" : "km/h")}";

    public static string Describe(CardioTotal total, string weightUnit) => string.Join(", ", new[]
    {
        Minutes(total.Minutes),
        total.DistanceKm is { } distance ? Distance(distance, weightUnit) : null,
        total.Calories is { } calories ? $"{calories} cal" : null,
    }.OfType<string>());
}
