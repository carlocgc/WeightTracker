using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using WeightTracker.Web.Data;
using WeightTracker.Web.Services;

namespace WeightTracker.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, "backup-tests", Guid.NewGuid().ToString("N"));
    private readonly MutableClock _clock = new() { UtcNow = new DateTime(2026, 6, 26, 9, 0, 0, DateTimeKind.Utc) };

    private string DatabasePath => Path.Combine(_root, "weighttracker.db");

    [Fact]
    public async Task Startup_AdoptsDatabaseCreatedBeforeMigrationsAndKeepsItsRows()
    {
        CreateUnversionedDatabase();

        await using var app = CreateApp();
        var response = await app.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(82.5m, (await db.WeightEntries.SingleAsync()).WeightKg);
        Assert.Equal(80m, (await db.AppSettings.SingleAsync()).GoalWeightKg);
        var backup = Assert.Single(scope.ServiceProvider.GetRequiredService<BackupService>().List());
        Assert.Equal(BackupKind.Upgrade, backup.Kind);
    }

    [Fact]
    public async Task Startup_IgnoresMigrationLockLeftByKilledProcess()
    {
        CreateUnversionedDatabase();
        using (var connection = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE \"__EFMigrationsLock\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Timestamp\" TEXT NOT NULL); INSERT INTO \"__EFMigrationsLock\" VALUES (1, '2026-01-01');";
            command.ExecuteNonQuery();
        }

        await using var app = CreateApp();
        var response = await app.CreateClient().GetAsync("/").WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_WritesReadableCopyOfCurrentData()
    {
        CreateUnversionedDatabase();
        await using var app = CreateApp();
        using var scope = app.Services.CreateScope();
        var backups = scope.ServiceProvider.GetRequiredService<BackupService>();

        var backup = await backups.CreateAsync(BackupKind.Manual);

        using var connection = new SqliteConnection($"Data Source={backups.FindPath(backup.Name)};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT WeightKg FROM WeightEntries";
        Assert.Equal("82.5", command.ExecuteScalar());
        Assert.Empty(Directory.EnumerateFiles(backups.DirectoryPath!, "*.tmp"));
    }

    [Fact]
    public async Task RunScheduled_WaitsForIntervalAndPrunesOnlyAutomaticBackups()
    {
        await using var app = CreateApp(intervalHours: 0);
        using (var scope = app.Services.CreateScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<BackupService>().RunScheduledAsync());
        }

        await using var scheduled = CreateApp(intervalHours: 24, removeScheduler: true);
        using var scheduledScope = scheduled.Services.CreateScope();
        var backups = scheduledScope.ServiceProvider.GetRequiredService<BackupService>();
        await backups.CreateAsync(BackupKind.Manual);

        Assert.NotNull(await backups.RunScheduledAsync());
        var abandoned = Path.Combine(backups.DirectoryPath!, "weighttracker-old.tmp");
        await File.WriteAllTextAsync(abandoned, "partial");
        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow.AddDays(-2));
        _clock.UtcNow = _clock.UtcNow.AddHours(23);
        Assert.Null(await backups.RunScheduledAsync());

        _clock.UtcNow = _clock.UtcNow.AddHours(1).AddSeconds(-1);
        Assert.NotNull(await backups.RunScheduledAsync());
        Assert.False(File.Exists(abandoned));

        for (var day = 0; day < 3; day++)
        {
            _clock.UtcNow = _clock.UtcNow.AddHours(24);
            Assert.NotNull(await backups.RunScheduledAsync());
        }

        var files = backups.List();
        Assert.Equal(2, files.Count(file => file.Kind == BackupKind.Auto));
        Assert.Equal(_clock.UtcNow, files[0].CreatedAtUtc);
        Assert.Single(files, file => file.Kind == BackupKind.Manual);
    }

    [Theory]
    [InlineData("../weighttracker.db")]
    [InlineData("weighttracker.db")]
    [InlineData("weighttracker-20260626-090000000-manual.db")]
    [InlineData("")]
    public async Task Download_RejectsNamesThatAreNotListedBackups(string name)
    {
        await using var app = CreateApp();

        var response = await app.CreateClient().GetAsync($"/Backups?handler=Download&name={Uri.EscapeDataString(name)}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BackupsPage_ListsAndDownloadsBackup()
    {
        await using var app = CreateApp();
        string name;
        using (var scope = app.Services.CreateScope())
        {
            name = (await scope.ServiceProvider.GetRequiredService<BackupService>().CreateAsync(BackupKind.Manual)).Name;
        }

        var client = app.CreateClient();
        var html = await client.GetStringAsync("/Backups");
        var bytes = await client.GetByteArrayAsync($"/Backups?handler=Download&name={name}");

        Assert.Contains(name, html);
        Assert.StartsWith("SQLite format 3", System.Text.Encoding.ASCII.GetString(bytes));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // The schema released before migrations existed.
    private void CreateUnversionedDatabase()
    {
        Directory.CreateDirectory(_root);
        using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE "AppSettings" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AppSettings" PRIMARY KEY AUTOINCREMENT,
                "DisplayUnit" TEXT NOT NULL, "GoalWeightKg" TEXT NULL, "WeekStartsOn" INTEGER NOT NULL,
                "TimeZoneId" TEXT NOT NULL, "Theme" TEXT NOT NULL);
            CREATE TABLE "WeightEntries" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_WeightEntries" PRIMARY KEY AUTOINCREMENT,
                "EntryDate" TEXT NOT NULL, "WeightKg" TEXT NOT NULL, "Note" TEXT NULL,
                "CreatedAtUtc" TEXT NOT NULL, "UpdatedAtUtc" TEXT NOT NULL,
                CONSTRAINT "CK_WeightEntries_WeightKg_Valid" CHECK (CAST(WeightKg AS REAL) >= 0.1 AND CAST(WeightKg AS REAL) <= 1000 AND CAST(WeightKg AS REAL) = ROUND(CAST(WeightKg AS REAL), 3)));
            CREATE UNIQUE INDEX "IX_WeightEntries_EntryDate" ON "WeightEntries" ("EntryDate");
            INSERT INTO "AppSettings" VALUES (1, 'kg', '80.0', 1, 'Europe/London', 'dark');
            INSERT INTO "WeightEntries" VALUES (1, '2026-06-25', '82.5', NULL, '2026-06-25 08:00:00', '2026-06-25 08:00:00');
            """;
        command.ExecuteNonQuery();
    }

    private WebApplicationFactory<Program> CreateApp(int intervalHours = 0, bool removeScheduler = false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ConnectionStrings:WeightTracker", $"Data Source={DatabasePath}");
            builder.UseSetting("DataProtection:KeysPath", Path.Combine(_root, "keys"));
            builder.UseSetting("Backup:IntervalHours", intervalHours.ToString());
            builder.UseSetting("Backup:RetainCount", "2");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IClock>();
                services.AddSingleton<IClock>(_clock);
                services.SignInAsFirstUser();
                if (removeScheduler)
                {
                    services.Remove(services.Single(service => service.ImplementationType == typeof(BackupScheduler)));
                }
            });
        });

    private sealed class MutableClock : IClock
    {
        public DateTime UtcNow { get; set; }
    }
}
