using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;

namespace WeightTracker.Tests;

public sealed class DemoDataTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 6, 26);
    private readonly ServiceTestFixture _fixture = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"weighttracker-demo-{Guid.NewGuid():N}");

    public void Dispose()
    {
        _fixture.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Seed_FillsAnEmptyDatabaseOnce()
    {
        using var db = _fixture.CreateDbContext();
        db.AppSettings.Add(new AppSettings { UserId = User.FirstUserId });
        await db.SaveChangesAsync();

        await DemoData.SeedAsync(db, Today);
        var weights = await db.WeightEntries.CountAsync();
        var workouts = await db.Workouts.CountAsync();
        await DemoData.SeedAsync(db, Today.AddDays(30));

        Assert.InRange(weights, 400, 540);
        Assert.InRange(workouts, 80, 110);
        Assert.Equal(4, await db.Routines.CountAsync());
        Assert.Equal(weights, await db.WeightEntries.CountAsync());
        Assert.Equal(workouts, await db.Workouts.CountAsync());
        Assert.True(await db.WeightEntries.MaxAsync(entry => entry.EntryDate) < Today);
        Assert.True(await db.Workouts.MaxAsync(workout => workout.Date) < Today);
    }

    [Fact]
    public async Task Seed_LeavesRecordedDataAlone()
    {
        using var db = _fixture.CreateDbContext();
        db.WeightEntries.Add(new WeightEntry { UserId = User.FirstUserId, EntryDate = Today, WeightKg = 80 });
        await db.SaveChangesAsync();

        await DemoData.SeedAsync(db, Today);

        Assert.Equal(1, await db.WeightEntries.CountAsync());
        Assert.Equal(0, await db.Workouts.CountAsync());
    }

    [Theory]
    [InlineData("Development", "true", true)]
    [InlineData("Development", "false", false)]
    [InlineData("Production", "true", false)]
    public async Task Startup_SeedsOnlyWhenAskedInDevelopment(string environment, string demoData, bool isSeeded)
    {
        var databasePath = Path.Combine(_root, "weighttracker.db");
        using (var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", environment);
            builder.UseSetting("ConnectionStrings:WeightTracker", $"Data Source={databasePath}");
            builder.UseSetting("Backup:IntervalHours", "0");
            builder.UseSetting("DemoData", demoData);
        }))
        {
            using var client = app.CreateClient();
        }

        using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT (SELECT COUNT(*) FROM WeightEntries) > 0 AND (SELECT COUNT(*) FROM Workouts) > 0";
        Assert.Equal(isSeeded, (long)command.ExecuteScalar()! == 1);
    }
}
