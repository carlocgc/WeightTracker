using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;

namespace WeightTracker.Web.Services;

public sealed class WeightEntryService(
    WeightTrackerDbContext db,
    SettingsService settingsService,
    ILocalDateProvider localDateProvider,
    IClock clock)
{
    public const decimal MinimumWeightKg = 0.1m;
    public const decimal MaximumWeightKg = 1000m;

    /// <summary>Statistics look back from the first entry, which fails at the start of the calendar.</summary>
    public static readonly DateOnly MinimumDate = new(1900, 1, 1);

    public async Task<WeightEntry> SaveAsync(
        DateOnly entryDate,
        decimal weight,
        CancellationToken cancellationToken = default)
    {
        var today = await localDateProvider.GetTodayAsync(cancellationToken);
        if (entryDate > today || entryDate < MinimumDate)
        {
            throw new ArgumentOutOfRangeException(nameof(entryDate));
        }

        var settings = await settingsService.GetAsync(cancellationToken);
        var weightKg = decimal.Round(WeightConversionService.ToKilograms(weight, settings.DisplayUnit), 3);
        if (weightKg is < MinimumWeightKg or > MaximumWeightKg)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        var now = clock.UtcNow;
        var entry = await db.WeightEntries.SingleOrDefaultAsync(
            item => item.EntryDate == entryDate,
            cancellationToken);

        if (entry is null)
        {
            entry = new WeightEntry
            {
                EntryDate = entryDate,
                CreatedAtUtc = now,
            };
            db.WeightEntries.Add(entry);
        }

        entry.WeightKg = weightKg;
        entry.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);

        return entry;
    }

    public Task<WeightEntry?> GetByDateAsync(
        DateOnly entryDate,
        CancellationToken cancellationToken = default) =>
        db.WeightEntries
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.EntryDate == entryDate, cancellationToken);

    public Task<List<WeightEntry>> GetRangeAsync(
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken = default) =>
        db.WeightEntries
            .AsNoTracking()
            .Where(item => item.EntryDate >= start && item.EntryDate <= end)
            .OrderBy(item => item.EntryDate)
            .ToListAsync(cancellationToken);

    public async Task<bool> DeleteAsync(
        DateOnly entryDate,
        CancellationToken cancellationToken = default)
    {
        var entry = await db.WeightEntries.SingleOrDefaultAsync(
            item => item.EntryDate == entryDate,
            cancellationToken);
        if (entry is null)
        {
            return false;
        }

        db.WeightEntries.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}
