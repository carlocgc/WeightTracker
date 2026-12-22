using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Data;

public static class DatabaseInitializer
{
    public static string NormalizeSqliteConnectionString(string connectionString, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) || builder.DataSource == ":memory:")
        {
            return connectionString;
        }

        if (!Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRootPath, builder.DataSource));
        }

        return builder.ConnectionString;
    }

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>();
        var environment = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();

        EnsureSqliteDirectory(db, environment);
        await MigrateAsync(db, scope.ServiceProvider.GetRequiredService<BackupService>(), cancellationToken);

        if (!await db.AppSettings.IgnoreQueryFilters().AnyAsync(settings => settings.UserId == User.FirstUserId, cancellationToken)
            && await db.Users.AnyAsync(user => user.Id == User.FirstUserId, cancellationToken))
        {
            db.AppSettings.Add(new AppSettings { UserId = User.FirstUserId });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task MigrateAsync(
        WeightTrackerDbContext db,
        BackupService backupService,
        CancellationToken cancellationToken)
    {
        var tableCount = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'WeightEntries'")
            .SingleAsync(cancellationToken);
        if (tableCount > 0)
        {
            await AdoptUnversionedDatabaseAsync(db, cancellationToken);
        }

        if (!(await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        if (tableCount > 0 && backupService.DirectoryPath is not null)
        {
            await backupService.CreateAsync(BackupKind.Upgrade, cancellationToken);
        }

        // A process killed while migrating leaves its lock behind, and EF would then wait for it forever.
        // Only one instance uses the database, so any lock found here is stale.
        await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"__EFMigrationsLock\"", cancellationToken);

        await db.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>
    /// Releases before migrations built the schema with EnsureCreated. That schema equals the first migration,
    /// so record it as applied instead of trying to create the tables again.
    /// </summary>
    private static async Task AdoptUnversionedDatabaseAsync(WeightTrackerDbContext db, CancellationToken cancellationToken)
    {
        var history = db.GetService<IHistoryRepository>();
        if (await history.ExistsAsync(cancellationToken))
        {
            return;
        }

        var baseline = new HistoryRow(db.Database.GetMigrations().First(), ProductInfo.GetVersion());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(history.GetCreateScript(), cancellationToken);
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(baseline), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureSqliteDirectory(WeightTrackerDbContext db, IWebHostEnvironment environment)
    {
        var connectionString = db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
        if (string.IsNullOrWhiteSpace(dataSource) || dataSource == ":memory:")
        {
            return;
        }

        var databasePath = Path.IsPathRooted(dataSource)
            ? dataSource
            : Path.Combine(environment.ContentRootPath, dataSource);
        var databaseDirectory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }
    }
}
