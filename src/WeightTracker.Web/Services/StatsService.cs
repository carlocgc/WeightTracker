using WeightTracker.Web.Models;

namespace WeightTracker.Web.Services;

public sealed record MonthlyStat(DateOnly Month, decimal AverageKg, decimal LowKg, decimal HighKg, int EntryCount);

public sealed record PacePoint(DateOnly Date, decimal KgPerWeek);

public sealed record WeekdayStat(DayOfWeek Day, decimal DeviationKg);

public sealed record WeightStats(
    decimal? PaceKgPerWeek,
    decimal? YearChangeKg,
    decimal? TotalChangeKg,
    decimal? Bmi,
    int CurrentStreakDays,
    int LongestStreakDays,
    int LoggedDays,
    int LoggableDays,
    IReadOnlyList<MonthlyStat> Months,
    IReadOnlyList<PacePoint> Pace,
    IReadOnlyList<WeekdayStat> Weekdays);

public static class StatsService
{
    private const int PaceWindowDays = 28;
    private const int MinimumPaceEntries = 4;
    private const int MinimumPaceSpanDays = 14;
    private const int PaceWeeks = 52;
    private const int ConsistencyDays = 30;
    private const int MinimumWeekdaySamples = 3;
    private const int YearBaselineSlackDays = 30;

    public static WeightStats Build(
        IEnumerable<WeightEntry> source,
        DateOnly today,
        DayOfWeek weekStartsOn,
        decimal? heightCm)
    {
        var entries = source.Where(entry => entry.EntryDate <= today).OrderBy(entry => entry.EntryDate).ToList();
        if (entries.Count == 0)
        {
            return new WeightStats(null, null, null, null, 0, 0, 0, 0, [], [], []);
        }

        var latest = entries[^1];
        var yearBaseline = entries.SkipLast(1).LastOrDefault(entry => entry.EntryDate <= today.AddDays(-365)
            && entry.EntryDate >= today.AddDays(-365 - YearBaselineSlackDays));
        var (currentStreak, longestStreak) = Streaks(entries, today);
        var heightM = heightCm / 100m;

        return new WeightStats(
            PaceAt(entries, today),
            yearBaseline is null ? null : latest.WeightKg - yearBaseline.WeightKg,
            entries.Count < 2 ? null : latest.WeightKg - entries[0].WeightKg,
            heightM is > 0 ? decimal.Round(latest.WeightKg / (heightM.Value * heightM.Value), 1) : null,
            currentStreak,
            longestStreak,
            entries.Count(entry => entry.EntryDate > today.AddDays(-ConsistencyDays)),
            Math.Min(ConsistencyDays, today.DayNumber - entries[0].EntryDate.DayNumber + 1),
            entries
                .GroupBy(entry => new DateOnly(entry.EntryDate.Year, entry.EntryDate.Month, 1))
                .Select(month => new MonthlyStat(
                    month.Key,
                    decimal.Round(month.Average(entry => entry.WeightKg), 3),
                    month.Min(entry => entry.WeightKg),
                    month.Max(entry => entry.WeightKg),
                    month.Count()))
                .ToList(),
            Enumerable.Range(0, PaceWeeks)
                .Select(weeksAgo => today.AddDays(-7 * (PaceWeeks - 1 - weeksAgo)))
                .Select(date => (Date: date, Pace: PaceAt(entries, date)))
                .Where(point => point.Pace.HasValue)
                .Select(point => new PacePoint(point.Date, point.Pace!.Value))
                .ToList(),
            Weekdays(entries, weekStartsOn));
    }

    /// <summary>Slope of the best-fit line over four weeks, which one unusual day can't swing the way start-to-end change can.</summary>
    private static decimal? PaceAt(IEnumerable<WeightEntry> entries, DateOnly date)
    {
        var window = entries
            .Where(entry => entry.EntryDate > date.AddDays(-PaceWindowDays) && entry.EntryDate <= date)
            .ToList();
        if (window.Count < MinimumPaceEntries
            || window[^1].EntryDate.DayNumber - window[0].EntryDate.DayNumber < MinimumPaceSpanDays)
        {
            return null;
        }

        var meanDay = window.Average(entry => (decimal)entry.EntryDate.DayNumber);
        var meanWeight = window.Average(entry => entry.WeightKg);
        var covariance = window.Sum(entry => (entry.EntryDate.DayNumber - meanDay) * (entry.WeightKg - meanWeight));
        var variance = window.Sum(entry => (entry.EntryDate.DayNumber - meanDay) * (entry.EntryDate.DayNumber - meanDay));

        return decimal.Round(covariance / variance * 7, 3);
    }

    private static (int Current, int Longest) Streaks(IReadOnlyList<WeightEntry> entries, DateOnly today)
    {
        var run = 0;
        var longest = 0;
        DateOnly? previous = null;
        foreach (var entry in entries)
        {
            run = previous?.AddDays(1) == entry.EntryDate ? run + 1 : 1;
            longest = Math.Max(longest, run);
            previous = entry.EntryDate;
        }

        // Today may not be logged yet, so a run that reached yesterday is still alive.
        return (previous >= today.AddDays(-1) ? run : 0, longest);
    }

    /// <summary>How each weekday compares with the week around it, so a long-term trend doesn't skew the pattern.</summary>
    private static List<WeekdayStat> Weekdays(IReadOnlyList<WeightEntry> entries, DayOfWeek weekStartsOn)
    {
        var weights = entries.ToDictionary(entry => entry.EntryDate, entry => entry.WeightKg);
        var deviations = new List<(DayOfWeek Day, decimal Deviation)>();
        foreach (var entry in entries)
        {
            var week = Enumerable.Range(-3, 7)
                .Select(offset => weights.TryGetValue(entry.EntryDate.AddDays(offset), out var weight) ? weight : (decimal?)null)
                .ToList();
            if (week.All(weight => weight.HasValue))
            {
                deviations.Add((entry.EntryDate.DayOfWeek, entry.WeightKg - week.Average()!.Value));
            }
        }

        var days = deviations.GroupBy(item => item.Day).Where(day => day.Count() >= MinimumWeekdaySamples).ToList();
        return days.Count < 7
            ? []
            : days
                .OrderBy(day => ((int)day.Key - (int)weekStartsOn + 7) % 7)
                .Select(day => new WeekdayStat(day.Key, decimal.Round(day.Average(item => item.Deviation), 3)))
                .ToList();
    }
}
