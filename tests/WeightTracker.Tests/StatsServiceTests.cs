using WeightTracker.Web.Models;
using WeightTracker.Web.Services;

namespace WeightTracker.Tests;

public sealed class StatsServiceTests
{
    private static readonly DateOnly Today = new(2026, 6, 26);

    [Fact]
    public void Build_HandlesNoEntriesAndSingleEntry()
    {
        var empty = StatsService.Build([], Today, DayOfWeek.Monday, 180m);
        var single = StatsService.Build([Entry(0, 81m)], Today, DayOfWeek.Monday, 180m);

        Assert.Null(empty.Bmi);
        Assert.Empty(empty.Months);
        Assert.Equal(25.0m, single.Bmi);
        Assert.Null(single.PaceKgPerWeek);
        Assert.Null(single.TotalChangeKg);
        Assert.Equal((1, 1, 1, 1), (single.CurrentStreakDays, single.LongestStreakDays, single.LoggedDays, single.LoggableDays));
        Assert.Null(StatsService.Build([Entry(0, 81m)], Today, DayOfWeek.Monday, null).Bmi);
    }

    [Fact]
    public void Pace_IsWeeklySlopeOfRecentEntries()
    {
        var entries = Enumerable.Range(0, 60).Select(daysAgo => Entry(daysAgo, 80m + daysAgo * 0.1m));

        var stats = StatsService.Build(entries, Today, DayOfWeek.Monday, null);

        Assert.Equal(-0.7m, stats.PaceKgPerWeek);
        Assert.All(stats.Pace, point => Assert.Equal(-0.7m, point.KgPerWeek));
        Assert.Equal(Today, stats.Pace[^1].Date);
    }

    [Fact]
    public void Pace_NeedsEntriesSpreadOverTwoWeeks()
    {
        var entries = Enumerable.Range(0, 7).Select(daysAgo => Entry(daysAgo, 80m + daysAgo));

        Assert.Null(StatsService.Build(entries, Today, DayOfWeek.Monday, null).PaceKgPerWeek);
    }

    [Fact]
    public void Streaks_SurviveUntilADayIsMissed()
    {
        WeightEntry[] throughYesterday = [Entry(1, 80m), Entry(2, 80m), Entry(5, 80m), Entry(6, 80m), Entry(7, 80m)];
        WeightEntry[] throughDayBefore = [Entry(2, 80m), Entry(3, 80m)];

        var alive = StatsService.Build(throughYesterday, Today, DayOfWeek.Monday, null);
        var ended = StatsService.Build(throughDayBefore, Today, DayOfWeek.Monday, null);

        Assert.Equal((2, 3), (alive.CurrentStreakDays, alive.LongestStreakDays));
        Assert.Equal((0, 2), (ended.CurrentStreakDays, ended.LongestStreakDays));
    }

    [Fact]
    public void Months_SummariseEachCalendarMonth()
    {
        WeightEntry[] entries = [Entry(0, 80m), Entry(1, 82m), Entry(40, 85m)];

        var months = StatsService.Build(entries, Today, DayOfWeek.Monday, null).Months;

        Assert.Equal(
            [new MonthlyStat(new(2026, 5, 1), 85m, 85m, 85m, 1), new MonthlyStat(new(2026, 6, 1), 81m, 80m, 82m, 2)],
            months);
    }

    [Fact]
    public void Weekdays_IgnoreTrendAndFollowWeekStart()
    {
        // A steady loss with Saturdays 0.7 kg heavier.
        var entries = Enumerable.Range(0, 70)
            .Select(daysAgo => Entry(daysAgo, 80m + daysAgo * 0.1m + (Today.AddDays(-daysAgo).DayOfWeek == DayOfWeek.Saturday ? 0.7m : 0m)));

        var weekdays = StatsService.Build(entries, Today, DayOfWeek.Sunday, null).Weekdays;

        Assert.Equal(DayOfWeek.Sunday, weekdays[0].Day);
        Assert.Equal(new WeekdayStat(DayOfWeek.Saturday, 0.6m), weekdays[6]);
        Assert.All(weekdays.Take(6), day => Assert.Equal(-0.1m, day.DeviationKg));
    }

    [Theory]
    [InlineData(370, -10)]
    [InlineData(300, null)]
    [InlineData(2000, null)]
    public void YearChange_NeedsAnEntryFromAboutAYearAgo(int daysAgo, int? expected)
    {
        var stats = StatsService.Build([Entry(daysAgo, 90m), Entry(0, 80m)], Today, DayOfWeek.Monday, null);

        Assert.Equal((decimal?)expected, stats.YearChangeKg);
        Assert.Equal(-10m, stats.TotalChangeKg);
    }

    [Theory]
    [InlineData("180.5", true)]
    [InlineData("272.4", false)]
    [InlineData("99999999999", false)]
    public void Height_IsRangeCheckedWithoutOverflow(string height, bool valid)
    {
        var range = typeof(WeightTracker.Web.Pages.SettingsModel).GetProperty("HeightCm")!
            .GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.RangeAttribute), false)
            .Cast<System.ComponentModel.DataAnnotations.RangeAttribute>().Single();

        Assert.Equal(valid, range.IsValid(decimal.Parse(height, System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static WeightEntry Entry(int daysAgo, decimal weightKg) =>
        new() { EntryDate = Today.AddDays(-daysAgo), WeightKg = weightKg };
}
