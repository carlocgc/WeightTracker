using WeightTracker.Web.Data;
using WeightTracker.Web.Models;
using WeightTracker.Web.Pages;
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
    public async Task TimedExercises_AreLoggedInSeconds()
    {
        using var db = _fixture.CreateDbContext();
        var service = Service(db);
        var workout = (await service.StartAsync(null))!;
        await service.AddAsync(workout.Id, "plank");
        var set = workout.Sets[0];

        Assert.Equal(30, set.Reps);
        Assert.Contains("seconds", await service.SaveAsync(workout.Id, null, [new() { Id = set.Id, Reps = 3601, Done = true }]));
        Assert.Null(await service.SaveAsync(workout.Id, null, [new() { Id = set.Id, Reps = 150, Done = true }]));

        var plank = ExerciseCatalog.Find("plank");
        Assert.Equal("150 sec", WorkoutsModel.FormatSet(0, 150, "kg", plank));
        Assert.Equal("10.0 kg for 60 sec", WorkoutsModel.FormatSet(10, 60, "kg", plank));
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
    public async Task Cardio_IsPlannedAndLoggedInMinutesAndDistance()
    {
        using var db = _fixture.CreateDbContext();
        await new SettingsService(db).UpdateAsync("lb", null, DayOfWeek.Monday, "UTC", "dark");
        var service = Service(db);
        var routine = (await new RoutineService(db).SaveAsync(null, "Cardio", [new("treadmill", 1, 150)])).Routine!;
        var workout = (await service.StartAsync(routine.Id))!;
        await service.AddAsync(workout.Id, "stair-master");
        Assert.Equal([150m, 20m], workout.Sets.Select(set => set.Minutes!.Value));
        var id = workout.Sets[0].Id;

        Assert.NotNull(await service.SaveAsync(workout.Id, null, [new() { Id = id, Done = true }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, null, [new() { Id = id, Minutes = 601 }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, null, [new() { Id = id, Minutes = 5, Distance = -1 }]));
        Assert.NotNull(await service.SaveAsync(workout.Id, null, [new() { Id = id, Minutes = 5, Calories = 10001 }]));
        Assert.Null(await service.SaveAsync(workout.Id, null, [new() { Id = id, Minutes = 30.5m, Distance = 3, Calories = 0, Done = true }]));

        var set = Assert.Single((await service.GetPerformedSetsAsync())["treadmill"]);
        Assert.Equal((30.5m, 4.828m, (int?)null), (set.Minutes!.Value, set.DistanceKm!.Value, set.Calories));
        Assert.Equal("3 mi", CardioFormat.Distance(set.DistanceKm.Value, "lb"));
    }

    [Fact]
    public void CardioProgress_TotalsSessionsAndWeeks()
    {
        PerformedSet Set(int workout, int daysAgo, decimal minutes, decimal? km = null, int? calories = null) =>
            new(workout, Today.AddDays(-daysAgo), "treadmill", 1, 0, 0, minutes, km, calories);

        // Today is a Friday, so 4 days ago is Monday of this week.
        var progress = new CardioProgress(
            [Set(1, 7, 30, 5), Set(2, 4, 20, 4, 200), Set(2, 4, 25), Set(3, 0, 10, 1, 50)], DayOfWeek.Monday);

        Assert.Equal([30m, 45m, 10m], progress.Sessions.Select(session => session.Minutes));
        Assert.Equal([(30m, 5m, null), (55m, 5m, 250)], progress.Weeks.Select(week => (week.Minutes, week.DistanceKm!.Value, week.Calories)));
        Assert.Equal(
            [("Longest", "45 min"), ("Farthest", "5 km"), ("Fastest", "12.0 km/h"), ("Most calories", "200 cal")],
            progress.Bests("kg").Select(best => (best.Name, best.Value)));
        Assert.Equal("45 min, 4 km, 200 cal", CardioFormat.Describe(progress.Sessions[1], "kg"));
        Assert.Equal(["Longest"], new CardioProgress([Set(1, 0, 10)], DayOfWeek.Monday).Bests("kg").Select(best => best.Name));
        Assert.Empty(new CardioProgress([], DayOfWeek.Monday).Bests("kg"));
    }

    [Fact]
    public async Task Progress_SurvivesDeletingTheRoutineAndSpansRoutines()
    {
        using var db = _fixture.CreateDbContext();
        var routines = new RoutineService(db);
        var service = Service(db);
        foreach (var name in new[] { "Push", "Full body" })
        {
            var routine = (await routines.SaveAsync(null, name, [new("bench-press", 1, 8)])).Routine!;
            var workout = (await service.StartAsync(routine.Id))!;
            Assert.Null(await service.SaveAsync(workout.Id, null, [new SetInput { Id = workout.Sets[0].Id, Weight = 60, Reps = 8, Done = true }]));
            Assert.True(await routines.DeleteAsync(routine.Id));
        }

        using var readDb = _fixture.CreateDbContext();
        Assert.Empty(readDb.Routines);
        Assert.Equal(2, (await Service(readDb).GetPerformedSetsAsync())["bench-press"].Count());
    }

    [Fact]
    public void Sessions_AreNewestFirstByDateNotByWhenTheyWereEntered()
    {
        var progress = new ExerciseProgress(
            [
                new(1, Today, "deadlift", 1, 100m, 5),
                new(2, Today.AddDays(-7), "deadlift", 2, 95m, 5),
                new(2, Today.AddDays(-7), "deadlift", 1, 90m, 5),
            ],
            DayOfWeek.Monday);

        Assert.Equal([1, 2], progress.Sessions.Select(session => session.Key));
        Assert.Equal([90m, 95m], progress.Sessions.Last().Select(set => set.WeightKg));
    }

    [Fact]
    public async Task RemoveSet_RenumbersThatExerciseOnly()
    {
        using var db = _fixture.CreateDbContext();
        var service = Service(db);
        var workout = (await service.StartAsync(null))!;
        await service.AddAsync(workout.Id, "bench-press");
        await service.AddAsync(workout.Id, "deadlift");
        await service.AddAsync(workout.Id, "treadmill");
        var second = workout.Sets.Single(set => set is { ExerciseSlug: "bench-press", SetNumber: 2 }).Id;
        var third = workout.Sets.Single(set => set is { ExerciseSlug: "bench-press", SetNumber: 3 }).Id;

        Assert.Equal("bench-press", await service.RemoveSetAsync(workout.Id, second));
        Assert.Null(await service.RemoveSetAsync(workout.Id, second));
        Assert.Equal("treadmill", await service.RemoveSetAsync(workout.Id, workout.Sets.Single(set => set.ExerciseSlug == "treadmill").Id));

        using var readDb = _fixture.CreateDbContext();
        var sets = (await Service(readDb).GetAsync(workout.Id))!.Sets;
        Assert.Equal(["bench-press 1", "bench-press 2", "deadlift 1", "deadlift 2", "deadlift 3"], sets.Select(set => $"{set.ExerciseSlug} {set.SetNumber}"));
        Assert.Equal(third, sets[1].Id);
        Assert.Equal(5, readDb.Set<WorkoutSet>().Count());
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
        using (var ownDb = _fixture.CreateDbContext())
        {
            Assert.Null(await other.RemoveSetAsync(id, ownDb.Set<WorkoutSet>().Single().Id));
            Assert.Single(ownDb.Set<WorkoutSet>());
        }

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
