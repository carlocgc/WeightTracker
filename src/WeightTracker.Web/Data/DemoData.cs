using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Data;

/// <summary>Made-up weights and workouts for debugging. The first account created owns them.</summary>
public static class DemoData
{
    private const int WeightDays = 540;
    private const int WorkoutWeeks = 26;

    private static readonly (string Template, DayOfWeek Day)[] Split =
    [
        ("push", DayOfWeek.Monday),
        ("pull", DayOfWeek.Tuesday),
        ("legs", DayOfWeek.Thursday),
        ("cardio", DayOfWeek.Friday),
    ];

    private static readonly Dictionary<string, decimal> StartingWeightsKg = new()
    {
        ["bench-press"] = 60, ["overhead-press"] = 40, ["incline-bench-press"] = 50, ["lateral-raise"] = 7.5m, ["triceps-pushdown"] = 20,
        ["deadlift"] = 100, ["pull-up"] = 0, ["seated-cable-row"] = 45, ["barbell-curl"] = 25, ["hammer-curl"] = 10,
        ["back-squat"] = 80, ["romanian-deadlift"] = 70, ["leg-press"] = 120, ["leg-curl"] = 35, ["calf-raise"] = 60,
    };

    /// <summary>Fills an empty database up to yesterday. Does nothing if anything has been recorded.</summary>
    public static async Task SeedAsync(WeightTrackerDbContext db, DateOnly today, CancellationToken cancellationToken = default)
    {
        if (await db.WeightEntries.IgnoreQueryFilters().AnyAsync(cancellationToken)
            || await db.Workouts.IgnoreQueryFilters().AnyAsync(cancellationToken)
            || await db.Routines.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        // A fixed seed, so every fresh demo database has the same numbers.
        var random = new Random(1);
        var settings = await db.AppSettings.IgnoreQueryFilters().SingleAsync(item => item.UserId == User.FirstUserId, cancellationToken);
        settings.GoalWeightKg = 80;
        settings.HeightCm = 178;

        db.WeightEntries.AddRange(Weights(today, random));
        var templates = Split.ToDictionary(item => item.Day, item => RoutineTemplates.All.Single(template => template.Slug == item.Template));
        db.Routines.AddRange(templates.Values.Select(template => new Routine
        {
            UserId = User.FirstUserId,
            Name = template.Name,
            Exercises = template.Items.Select((item, position) => new RoutineExercise
            {
                Position = position,
                ExerciseSlug = item.ExerciseSlug,
                Sets = item.Sets,
                Reps = item.Reps,
            }).ToList(),
        }));

        var firstDay = MetricsService.StartOfWeek(today, DayOfWeek.Monday).AddDays(-7 * WorkoutWeeks);
        for (var day = firstDay; day < today; day = day.AddDays(1))
        {
            // Everyone misses a session now and then.
            if (templates.TryGetValue(day.DayOfWeek, out var template) && random.Next(10) > 0)
            {
                db.Workouts.Add(CreateWorkout(template, day, (day.DayNumber - firstDay.DayNumber) / 7, random));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static IEnumerable<WeightEntry> Weights(DateOnly today, Random random)
    {
        for (var day = 0; day < WeightDays; day++)
        {
            if (random.Next(8) == 0)
            {
                continue;
            }

            var date = today.AddDays(day - WeightDays);
            var recordedAt = date.ToDateTime(new TimeOnly(7, 0), DateTimeKind.Utc);
            var weight = 92 - (9.0 * day / WeightDays) + Math.Sin(day / 25.0) + (random.NextDouble() * 1.2) - 0.6;
            yield return new WeightEntry
            {
                UserId = User.FirstUserId,
                EntryDate = date,
                WeightKg = decimal.Round((decimal)weight, 1),
                CreatedAtUtc = recordedAt,
                UpdatedAtUtc = recordedAt,
            };
        }
    }

    private static Workout CreateWorkout(RoutineTemplate template, DateOnly date, int week, Random random) => new()
    {
        UserId = User.FirstUserId,
        Name = template.Name,
        Date = date,
        Sets = template.Items
            .SelectMany((item, position) => Enumerable.Range(1, item.Sets).Select(number => CreateSet(item, position, number, week, random)))
            .ToList(),
    };

    private static WorkoutSet CreateSet(RoutineItem item, int position, int number, int week, Random random)
    {
        var set = new WorkoutSet { ExerciseSlug = item.ExerciseSlug, Position = position, SetNumber = number, IsDone = true };
        if (ExerciseCatalog.Find(item.ExerciseSlug)!.IsCardio)
        {
            var minutes = item.Reps + (week / 4) + random.Next(3);
            set.Minutes = minutes;
            set.DistanceKm = decimal.Round(minutes * (0.15m + (week * 0.001m)), 1);
            set.Calories = minutes * 11;
            return set;
        }

        // About 1% heavier a week, to the nearest 2.5 kg. Later sets lose a rep or two.
        set.WeightKg = decimal.Round(StartingWeightsKg[item.ExerciseSlug] * (1 + (week * 0.012m)) / 2.5m) * 2.5m;
        set.Reps = item.Reps - random.Next(number == 1 ? 1 : 3);
        return set;
    }
}
