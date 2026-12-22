using System.Xml.Linq;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Tests;

public sealed class WorkoutStatsTests
{
    // A Friday.
    private static readonly DateOnly Today = new(2026, 6, 26);

    [Fact]
    public void MuscleMap_CoversEveryStrengthExerciseWithKnownMuscles()
    {
        foreach (var exercise in ExerciseCatalog.All)
        {
            var muscles = MuscleMap.For(exercise.Slug);
            Assert.True(exercise.IsCardio == (muscles.Count == 0), exercise.Slug);
            Assert.All(muscles, item => Assert.Contains(item.Muscle, MuscleMap.Muscles));
            Assert.Equal(muscles.Count, muscles.DistinctBy(item => item.Muscle).Count());
        }
    }

    [Fact]
    public void MuscleFigure_DrawsEveryMuscle()
    {
        Assert.Equal(
            MuscleMap.Muscles.Order(),
            MuscleFigure.Front.Concat(MuscleFigure.Back).Select(shape => shape.Muscle).Distinct().Order());

        var svg = XElement.Parse(MuscleFigure.Render("Front & back", MuscleFigure.Front, muscle => ("level-low", $"<{muscle}>")));
        Assert.Contains(svg.Descendants("title"), title => title.Value == "<Chest>");
    }

    [Fact]
    public void Muscles_AverageMainAndHelpingSetsOverThePeriod()
    {
        // 28 days of history in a 30 day period is averaged over the 28.
        var sets = Sets(1, daysAgo: 27, "bench-press", 20).Concat(Sets(2, daysAgo: 0, "bench-press", 20)).ToList();

        var stats = new WorkoutStats(sets, Today, 30, DayOfWeek.Monday);

        Assert.Equal((10m, MuscleLevel.Good), Level(stats, "Chest"));
        Assert.Equal((5m, MuscleLevel.Medium), Level(stats, "Triceps"));
        Assert.Equal((0m, MuscleLevel.Low), Level(stats, "Calves"));
        Assert.Equal(MuscleMap.Muscles.Count, stats.Muscles.Count);

        // Only today's sets fall in the last week.
        Assert.Equal(20m, Level(new WorkoutStats(sets, Today, 7, DayOfWeek.Monday), "Chest").Item1);
    }

    [Fact]
    public void Totals_SeparateCardioAndCompareWithThePeriodBefore()
    {
        PerformedSet[] sets =
        [
            .. Sets(1, daysAgo: 8, "bench-press", 1),
            .. Sets(2, daysAgo: 1, "bench-press", 2),
            .. Sets(2, daysAgo: 1, "plank", 1),
            new(3, Today, "treadmill", 1, 0, 0, Minutes: 25),
            new(4, Today.AddDays(1), "bench-press", 1, 500, 5),
        ];

        var stats = new WorkoutStats(sets, Today, 7, DayOfWeek.Monday);

        Assert.Equal(new TrainingTotals(2, 3, 1000, 25), stats.Current);
        Assert.Equal(new TrainingTotals(1, 1, 500, 0), stats.Previous);
        Assert.Null(new WorkoutStats(sets, Today, 30, DayOfWeek.Monday).Previous);
    }

    [Fact]
    public void Streak_WaitsForThisWeekToEnd()
    {
        // The two weeks before this one, then a gap.
        var sets = new[] { 7, 14, 28 }.SelectMany(daysAgo => Sets(daysAgo, daysAgo, "dip", 1)).ToList();

        Assert.Equal(2, new WorkoutStats(sets, Today, 30, DayOfWeek.Monday).WeekStreak);
        Assert.Equal(3, new WorkoutStats([.. sets, .. Sets(1, 0, "dip", 1)], Today, 30, DayOfWeek.Monday).WeekStreak);
        Assert.Equal(0, new WorkoutStats(sets, Today.AddDays(14), 30, DayOfWeek.Monday).WeekStreak);
    }

    [Fact]
    public void Bests_SkipFirstSessionsAndOlderRecords()
    {
        PerformedSet[] sets =
        [
            new(1, Today.AddDays(-60), "bench-press", 1, 60, 8),
            new(2, Today.AddDays(-40), "bench-press", 1, 65, 8),
            new(3, Today.AddDays(-5), "bench-press", 1, 70, 8),
            new(4, Today.AddDays(-4), "bench-press", 1, 70, 7),
            new(4, Today.AddDays(-4), "dip", 1, 0, 12),
        ];

        Assert.Equal(3, Assert.Single(new WorkoutStats(sets, Today, 30, DayOfWeek.Monday).Bests).WorkoutId);
    }

    [Fact]
    public void NoSets_HasNothingToShow()
    {
        var stats = new WorkoutStats([], Today, 30, DayOfWeek.Monday);

        Assert.False(stats.HasSets);
        Assert.Equal(new TrainingTotals(0, 0, 0, 0), stats.Current);
    }

    private static IEnumerable<PerformedSet> Sets(int workoutId, int daysAgo, string slug, int count) =>
        Enumerable.Range(1, count).Select(number => new PerformedSet(workoutId, Today.AddDays(-daysAgo), slug, number, 100, 5));

    private static (decimal, MuscleLevel) Level(WorkoutStats stats, string muscle)
    {
        var load = stats.Muscles.Single(item => item.Muscle == muscle);
        return (load.SetsPerWeek, load.Level);
    }
}
