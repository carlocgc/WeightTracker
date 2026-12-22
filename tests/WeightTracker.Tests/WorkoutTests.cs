using WeightTracker.Web.Data;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Tests;

public sealed class WorkoutTests : IDisposable
{
    // A Friday.
    private static readonly DateOnly Today = new(2026, 6, 26);

    private readonly ServiceTestFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task Start_PlansRoutineSetsAtLastWeights()
    {
        await LogAsync(Today.AddDays(-7), "bench-press", (60m, 8), (62.5m, 6));
        using var db = _fixture.CreateDbContext();
        var routine = (await new RoutineService(db).SaveAsync(null, "Push", [new("bench-press", 3, 8), new("dip", 2, 10)])).Routine!;

        var workout = await Service(db).StartAsync(routine.Id);

        Assert.Equal(("Push", Today), (workout!.Name, workout.Date));
        Assert.Equal([60m, 62.5m, 62.5m, null, null], workout.Sets.Select(set => set.WeightKg));
        Assert.Equal([8, 8, 8, 10, 10], workout.Sets.Select(set => set.Reps));
        Assert.All(workout.Sets, set => Assert.False(set.IsDone));
        Assert.Null(await Service(db).StartAsync(routine.Id + 1));
    }

    [Fact]
    public async Task Save_RejectsBadValuesWithoutPartialChanges()
    {
        using var db = _fixture.CreateDbContext();
        var service = Service(db);
        var workout = (await service.StartAsync(null))!;
        await service.AddAsync(workout.Id, "bench-press");
        var ids = workout.Sets.Select(set => set.Id).ToList();
        SetInput Good() => new() { Id = ids[0], Weight = 60, Reps = 8, Done = true };

        Assert.NotNull(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = ids[1], Reps = 8, Done = true }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = ids[1], Weight = 60, Reps = 0, Done = true }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = ids[1], Weight = -1, Reps = 8 }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = ids[1], Weight = 1001, Reps = 8 }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = 999, Weight = 1, Reps = 8 }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, Today.AddDays(1), [Good()]));
        Assert.NotNull(await service.SaveAsync(workout.Id, new DateOnly(1, 1, 2), [Good()]));
        Assert.Empty(await service.GetPerformedSetsAsync());

        Assert.Null(await service.SaveAsync(workout.Id, Today, [Good(), new() { Id = ids[1], Reps = 8 }]));
        Assert.Single((await service.GetPerformedSetsAsync())["bench-press"]);
    }

    [Fact]
    public async Task Save_LeavesUnsentSetsAndDateAlone()
    {
        var id = await LogAsync(Today.AddDays(-1), "bench-press", (60m, 8), (62.5m, 6));
        using var db = _fixture.CreateDbContext();
        var service = Service(db);
        var first = (await service.GetAsync(id))!.Sets[0].Id;

        Assert.Null(await service.SaveAsync(id, null, [new() { Id = first, Weight = 65, Reps = 5, Done = true }]));

        var saved = (await service.GetAsync(id))!;
        Assert.Equal(Today.AddDays(-1), saved.Date);
        Assert.Equal([(65m, 5, true), (62.5m, 6, true)], saved.Sets.Select(set => (set.WeightKg!.Value, set.Reps, set.IsDone)));
    }

    [Fact]
    public async Task Save_ConvertsPoundsAndAllowsBlankBodyweight()
    {
        using var db = _fixture.CreateDbContext();
        await new SettingsService(db).UpdateAsync("lb", null, DayOfWeek.Monday, "Europe/London", "dark");
        var service = Service(db);
        var workout = (await service.StartAsync(null))!;
        await service.AddAsync(workout.Id, "bench-press");
        await service.AddAsync(workout.Id, "pull-up");

        Assert.Null(await service.SaveAsync(workout.Id, Today,
        [
            new() { Id = workout.Sets.First(set => set.ExerciseSlug == "bench-press").Id, Weight = 135, Reps = 5, Done = true },
            new() { Id = workout.Sets.First(set => set.ExerciseSlug == "pull-up").Id, Reps = 9, Done = true },
        ]));

        var sets = await service.GetPerformedSetsAsync();
        Assert.Equal("135.0 lb", WeightConversionService.Format(sets["bench-press"].Single().WeightKg, "lb"));
        Assert.Equal((0m, 9), (sets["pull-up"].Single().WeightKg, sets["pull-up"].Single().Reps));
    }

    [Fact]
    public async Task Progress_ShowsPreviousWeeksWithoutTheCurrentWorkout()
    {
        await LogAsync(Today.AddDays(-19), "deadlift", (100m, 5));
        await LogAsync(Today.AddDays(-7), "deadlift", (110m, 3), (105m, 5));
        await LogAsync(Today.AddDays(-5), "deadlift", (110m, 4));
        var currentId = await LogAsync(Today, "deadlift", (150m, 1));
        using var db = _fixture.CreateDbContext();
        var service = Service(db);

        var before = await service.GetPerformedSetsAsync(["deadlift"], await service.GetAsync(currentId));
        var progress = new ExerciseProgress(before["deadlift"], DayOfWeek.Monday);

        // Monday 15 to Sunday 21 June holds both sessions; the week before had none.
        Assert.Equal(
            [new WeeklyMax(new(2026, 6, 15), 110m, 4, 124.667m), null, new WeeklyMax(new(2026, 6, 1), 100m, 5, 116.667m)],
            progress.PreviousWeeks(Today, 3));
        Assert.Equal((110m, 4), (progress.Best!.WeightKg, progress.Best.Reps));

        // With weeks starting on Sunday, 21 June moves into the current week.
        Assert.Equal(3, new ExerciseProgress(before["deadlift"], DayOfWeek.Sunday).PreviousWeeks(Today, 1)[0]!.Reps);
    }

    [Fact]
    public void PersonalBests_AreSetsNoEarlierSessionMatchedForWeightAndReps()
    {
        PerformedSet Set(int workout, decimal weightKg, int reps, int number = 1) =>
            new(workout, Today.AddDays(workout), "deadlift", number, weightKg, reps);

        var progress = new ExerciseProgress(
            [
                Set(1, 100, 5), Set(1, 60, 10, 2),
                Set(2, 100, 5), Set(2, 100, 4, 2),
                Set(3, 100, 6), Set(3, 90, 8, 2),
                Set(4, 110, 2),
                Set(5, 90, 8),
            ],
            DayOfWeek.Monday);

        Assert.Equal([Set(4, 110, 2), Set(3, 100, 6), Set(1, 100, 5)], progress.PersonalBests(5));
        Assert.Equal([Set(4, 110, 2)], progress.PersonalBests(1));
        Assert.Empty(new ExerciseProgress([], DayOfWeek.Monday).PersonalBests(3));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(6, 120)]
    [InlineData(13, 0)]
    public void OneRepMax_UsesEpleyForShortSets(int reps, int expected)
    {
        Assert.Equal(expected, ExerciseProgress.OneRepMax(new PerformedSet(1, Today, "deadlift", 1, 100m, reps)));
    }

    [Fact]
    public async Task Workouts_AreInvisibleToOtherUsers()
    {
        var id = await LogAsync(Today, "deadlift", (150m, 1));
        using (var db = _fixture.CreateDbContext())
        {
            await new UserService(db, new SystemClock()).CreateAsync("sam", "correct horse", false);
        }

        using var otherDb = _fixture.CreateDbContext(userId: 2);
        var other = Service(otherDb);

        Assert.Null(await other.GetAsync(id));
        Assert.Empty(await other.ListRecentAsync(10));
        Assert.Empty(await other.GetPerformedSetsAsync());
        Assert.NotNull(await other.SaveAsync(id, Today, []));
        Assert.False(await other.AddAsync(id, "deadlift"));
        Assert.False(await other.DeleteAsync(id));
        Assert.Empty(otherDb.Set<WorkoutSet>());
    }

    private async Task<int> LogAsync(DateOnly date, string slug, params (decimal WeightKg, int Reps)[] sets)
    {
        using var db = _fixture.CreateDbContext();
        var workout = new Workout
        {
            Name = "Logged",
            Date = date,
            Sets = sets
                .Select((set, index) => new WorkoutSet
                {
                    ExerciseSlug = slug,
                    SetNumber = index + 1,
                    WeightKg = set.WeightKg,
                    Reps = set.Reps,
                    IsDone = true,
                })
                .ToList(),
        };
        db.Workouts.Add(workout);
        await db.SaveChangesAsync();
        return workout.Id;
    }

    private static WorkoutService Service(WeightTrackerDbContext db)
    {
        var settings = new SettingsService(db);
        return new WorkoutService(
            db,
            settings,
            new LocalDateProvider(settings, new FixedClock(new DateTime(2026, 6, 26, 9, 0, 0, DateTimeKind.Utc))));
    }
}
