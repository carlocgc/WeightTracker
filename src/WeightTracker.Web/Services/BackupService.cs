using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;

namespace WeightTracker.Web.Services;

public enum BackupKind
{
    Auto,
    Manual,
    Upgrade
}

public sealed record BackupFile(string Name, BackupKind Kind, DateTime CreatedAtUtc, long SizeBytes);

public sealed partial class BackupService(
    WeightTrackerDbContext db,
    IClock clock,
    IConfiguration configuration,
    IWebHostEnvironment environment)
{
    // The hourly check can land just before a backup is due. Without slack it would run an hour late.
    private static readonly TimeSpan ScheduleTolerance = TimeSpan.FromMinutes(5);

    private const string TimestampFormat = "yyyyMMdd-HHmmssfff";

    /// <summary>Hours between automatic backups. Zero or less turns them off.</summary>
    public int IntervalHours => configuration.GetValue("Backup:IntervalHours", 24);

    /// <summary>How many automatic backups to keep. Manual and pre-upgrade backups are never pruned.</summary>
    public int RetainCount => Math.Max(1, configuration.GetValue("Backup:RetainCount", 14));

    /// <summary>Null when the database has no file to sit beside, as with in-memory databases.</summary>
    public string? DirectoryPath
    {
        get
        {
            var dataSource = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
            if (string.IsNullOrWhiteSpace(dataSource) || dataSource == ":memory:")
            {
                return null;
            }

            var configured = configuration["Backup:Path"];
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dataSource, environment.ContentRootPath))!, "backups")
                : Path.GetFullPath(configured, environment.ContentRootPath);
        }
    }

    public async Task<BackupFile> CreateAsync(BackupKind kind, CancellationToken cancellationToken = default)
    {
        var directory = DirectoryPath
            ?? throw new InvalidOperationException("Backups need a file-based database.");
        Directory.CreateDirectory(directory);

        var createdAt = clock.UtcNow;
        var name = $"weighttracker-{createdAt.ToString(TimestampFormat, CultureInfo.InvariantCulture)}-{kind.ToString().ToLowerInvariant()}.db";
        var path = Path.Combine(directory, name);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            // VACUUM INTO gives a consistent single-file copy while the app keeps running; copying the file could miss the WAL.
            await db.Database.ExecuteSqlAsync($"VACUUM INTO {temporaryPath}", cancellationToken);
            File.Move(temporaryPath, path);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        return new BackupFile(name, kind, createdAt, new FileInfo(path).Length);
    }

    public IReadOnlyList<BackupFile> List()
    {
        if (DirectoryPath is not { } directory || !Directory.Exists(directory))
        {
            return [];
        }

        return new DirectoryInfo(directory).EnumerateFiles("weighttracker-*.db")
            .Select(file => (File: file, Match: BackupName().Match(file.Name)))
            .Where(item => item.Match.Success)
            .Select(item => new BackupFile(
                item.File.Name,
                Enum.Parse<BackupKind>(item.Match.Groups["kind"].Value, ignoreCase: true),
                DateTime.ParseExact(
                    item.Match.Groups["time"].Value,
                    TimestampFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                item.File.Length))
            .OrderByDescending(file => file.CreatedAtUtc)
            .ToList();
    }

    /// <summary>Resolves a listed backup to its full path. Names not in the list, including path tricks, give null.</summary>
    public string? FindPath(string? name) =>
        List().Any(file => file.Name == name) ? Path.Combine(DirectoryPath!, name!) : null;

    public bool Delete(string? name)
    {
        if (FindPath(name) is not { } path)
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    /// <summary>Creates an automatic backup if one is due, then prunes old automatic backups.</summary>
    public async Task<BackupFile?> RunScheduledAsync(CancellationToken cancellationToken = default)
    {
        if (IntervalHours <= 0 || DirectoryPath is null)
        {
            return null;
        }

        var latest = List().FirstOrDefault(file => file.Kind == BackupKind.Auto);
        if (latest is not null && clock.UtcNow - latest.CreatedAtUtc < TimeSpan.FromHours(IntervalHours) - ScheduleTolerance)
        {
            return null;
        }

        // Left behind if the app was killed while writing a backup.
        Directory.CreateDirectory(DirectoryPath);
        foreach (var abandoned in Directory.EnumerateFiles(DirectoryPath, "weighttracker-*.tmp")
            .Where(path => File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-1)))
        {
            File.Delete(abandoned);
        }

        var created = await CreateAsync(BackupKind.Auto, cancellationToken);
        foreach (var expired in List().Where(file => file.Kind == BackupKind.Auto).Skip(RetainCount))
        {
            Delete(expired.Name);
        }

        return created;
    }

    [GeneratedRegex(@"^weighttracker-(?<time>\d{8}-\d{9})-(?<kind>auto|manual|upgrade)\.db$")]
    private static partial Regex BackupName();
}

public sealed class BackupScheduler(IServiceScopeFactory scopeFactory, ILogger<BackupScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Checking hourly against the newest file keeps the schedule across restarts.
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var backup = await scope.ServiceProvider.GetRequiredService<BackupService>().RunScheduledAsync(stoppingToken);
                if (backup is not null)
                {
                    logger.LogInformation("Created automatic backup {Name}.", backup.Name);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Automatic backup failed. It will be retried in an hour.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
