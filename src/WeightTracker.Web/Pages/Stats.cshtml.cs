using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

public sealed class StatsModel(
    SettingsService settingsService,
    WeightEntryService entryService,
    ILocalDateProvider localDateProvider) : PageModel
{
    public string Unit { get; private set; } = "kg";

    public WeightStats Stats { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        var today = await localDateProvider.GetTodayAsync(cancellationToken);
        Unit = settings.DisplayUnit;
        Stats = StatsService.Build(
            await entryService.GetRangeAsync(DateOnly.MinValue, today, cancellationToken),
            today,
            settings.WeekStartsOn,
            settings.HeightCm);
    }

    public string Format(decimal? valueKg) => WeightConversionService.Format(valueKg, Unit);

    public string FormatSigned(decimal? valueKg) => WeightConversionService.FormatSigned(valueKg, Unit);

    /// <summary>Converts a weight or a signed difference for charts.</summary>
    public decimal ToUnit(decimal valueKg) =>
        valueKg == 0 ? 0 : WeightConversionService.FromKilograms(Math.Abs(valueKg), Unit) * Math.Sign(valueKg);
}
