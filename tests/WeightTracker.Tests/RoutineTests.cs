using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Tests;

public sealed class RoutineTests
{
    public static TheoryData<string> Slugs => new(ExerciseCatalog.All.Select(exercise => exercise.Slug));

    [Theory]
    [MemberData(nameof(Slugs))]
    public void Animation_StaysInFrameAndNeverJumps(string slug)
    {
        var exercise = ExerciseCatalog.Find(slug)!;

        // Turning more than half a circle means a limb goes the long way round.
        foreach (var angle in typeof(Pose).GetProperties().Where(property => property.Name is not (nameof(Pose.Lift) or nameof(Pose.TorsoLength) or nameof(Pose.ForearmLength))))
        {
            if (angle.GetValue(exercise.Motion.Start) is double from && angle.GetValue(exercise.Motion.End) is double to)
            {
                Assert.InRange(Math.Abs(to - from), 0, 180);
            }
        }

        var svg = XElement.Parse(ExerciseAnimation.Render(exercise.Motion, exercise.Name));

        foreach (var animation in svg.Descendants("animate"))
        {
            var frames = animation.Attribute("values")!.Value.Split(';')
                .Select(frame => Regex.Matches(frame, @"-?\d+(\.\d+)?").Select(match => double.Parse(match.Value, CultureInfo.InvariantCulture)).ToArray())
                .ToList();
            Assert.Equal(17, frames.Count);
            Assert.Equal(frames[0], frames[^1]);

            // Fast lifts and jumps move up to about 27 units per frame. A bigger step is a joint flipping over.
            Assert.All(frames.Zip(frames.Skip(1)), pair =>
                Assert.All(pair.First.Zip(pair.Second), step => Assert.InRange(Math.Abs(step.First - step.Second), 0, 30)));
            if (animation.Parent!.Attribute("class")!.Value != "load")
            {
                Assert.All(frames.SelectMany(frame => frame), value => Assert.InRange(value, 0, 140));
            }
        }
    }

    [Fact]
    public async Task Templates_UseKnownExercisesWithinLimits()
    {
        using var fixture = new ServiceTestFixture();
        foreach (var template in RoutineTemplates.All)
        {
            using var db = fixture.CreateDbContext();
            var result = await new RoutineService(db).SaveAsync(null, template.Name, template.Items);
            Assert.True(result.Error is null, $"{template.Slug}: {result.Error}");
        }

        Assert.Equal(RoutineTemplates.All.Count, RoutineTemplates.All.DistinctBy(template => template.Slug).Count());
    }

    [Fact]
    public async Task Save_ReplacesExercisesInOrder()
    {
        using var fixture = new ServiceTestFixture();
        int id;
        using (var db = fixture.CreateDbContext())
        {
            id = (await new RoutineService(db).SaveAsync(null, " Mine ", [new("deadlift", 3, 5), new("dip", 3, 8)])).Routine!.Id;
        }

        using (var db = fixture.CreateDbContext())
        {
            Assert.Null((await new RoutineService(db).SaveAsync(id, "Mine", [new("pull-up", 4, 6), new("deadlift", 1, 5)])).Error);
        }

        using var readDb = fixture.CreateDbContext();
        var routine = await new RoutineService(readDb).GetAsync(id);
        Assert.Equal(["pull-up", "deadlift"], routine!.Exercises.Select(item => item.ExerciseSlug));
        Assert.Equal(2, readDb.Set<Web.Models.RoutineExercise>().Count());
    }

    [Fact]
    public async Task SetActive_SurvivesEditing()
    {
        using var fixture = new ServiceTestFixture();
        using var db = fixture.CreateDbContext();
        var service = new RoutineService(db);
        var id = (await service.SaveAsync(null, "Mine", [new("dip", 3, 8)])).Routine!.Id;
        Assert.True((await service.ListAsync()).Single().IsActive);

        Assert.True(await service.SetActiveAsync(id, false));
        using var editDb = fixture.CreateDbContext();
        await new RoutineService(editDb).SaveAsync(id, "Renamed", [new("dip", 3, 10)]);

        Assert.False((await service.ListAsync()).Single().IsActive);
        Assert.False(await service.SetActiveAsync(id + 1, true));
    }

    [Fact]
    public async Task Save_RejectsInvalidRoutines()
    {
        using var fixture = new ServiceTestFixture();
        using var db = fixture.CreateDbContext();
        var service = new RoutineService(db);

        Assert.NotNull((await service.SaveAsync(null, " ", [new("dip", 3, 8)])).Error);
        Assert.NotNull((await service.SaveAsync(null, "Empty", [])).Error);
        Assert.NotNull((await service.SaveAsync(null, "Unknown", [new("moon-walk", 3, 8)])).Error);
        Assert.NotNull((await service.SaveAsync(null, "Twice", [new("dip", 3, 8), new("dip", 3, 8)])).Error);
        Assert.NotNull((await service.SaveAsync(null, "Sets", [new("dip", 0, 8)])).Error);
        Assert.Empty(await service.ListAsync());
    }

    [Fact]
    public async Task Routines_AreInvisibleToOtherUsers()
    {
        using var fixture = new ServiceTestFixture();
        int id;
        using (var db = fixture.CreateDbContext())
        {
            await new UserService(db, new SystemClock()).CreateAsync("sam", "correct horse", false);
            id = (await new RoutineService(db).SaveAsync(null, "Mine", [new("dip", 3, 8)])).Routine!.Id;
        }

        using var otherDb = fixture.CreateDbContext(userId: 2);
        var other = new RoutineService(otherDb);

        Assert.Empty(await other.ListAsync());
        Assert.Null(await other.GetAsync(id));
        Assert.NotNull((await other.SaveAsync(id, "Stolen", [new("dip", 3, 8)])).Error);
        Assert.False(await other.SetActiveAsync(id, false));
        Assert.False(await other.DeleteAsync(id));
        Assert.Empty(otherDb.Set<Web.Models.RoutineExercise>());
    }

    [Fact]
    public async Task PublicRoutines_AreOptInAndOnlyCopied()
    {
        using var fixture = new ServiceTestFixture();
        using var db = fixture.CreateDbContext();
        await new UserService(db, new SystemClock()).CreateAsync("sam", "correct horse", false);
        var mine = new RoutineService(db);
        var id = (await mine.SaveAsync(null, "Mine", [new("dip", 3, 8), new("plank", 2, 40)])).Routine!.Id;
        using var otherDb = fixture.CreateDbContext(userId: 2);
        var other = new RoutineService(otherDb);

        Assert.Empty(await other.ListPublicAsync());
        Assert.Null(await other.CopyPublicAsync(id));
        Assert.False(await other.SetPublicAsync(id, true));

        Assert.True(await mine.SetPublicAsync(id, true));
        Assert.Empty(await mine.ListPublicAsync());
        Assert.Equal("admin", Assert.Single(await other.ListPublicAsync()).OwnerName);
        Assert.Null(await other.GetAsync(id));
        Assert.NotNull((await other.SaveAsync(id, "Stolen", [new("dip", 3, 8)])).Error);
        Assert.False(await other.DeleteAsync(id));

        var copy = await other.CopyPublicAsync(id);
        Assert.False(copy!.IsPublic);
        Assert.Equal(2, copy.UserId);
        Assert.Equal([("dip", 3, 8), ("plank", 2, 40)], copy.Exercises.Select(item => (item.ExerciseSlug, item.Sets, item.Reps)));

        await mine.SetPublicAsync(id, false);
        Assert.Empty(await other.ListPublicAsync());
        Assert.Single(await other.ListAsync());
    }
}
