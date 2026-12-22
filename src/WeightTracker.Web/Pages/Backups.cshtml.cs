using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

/// <summary>Everyone manages their own weight data here. Database backups hold every user's data, so only admins see or use them.</summary>
public sealed class BackupsModel(
    BackupService backupService,
    WeightDataService weightDataService,
    ILocalDateProvider localDateProvider,
    ILogger<BackupsModel> logger) : PageModel
{
    [BindProperty]
    public IFormFile? ImportFile { get; set; }

    [BindProperty]
    public string? DeleteAllConfirmation { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public IReadOnlyList<BackupFile> Backups { get; private set; } = [];

    public bool IsAdmin => User.IsInRole(UserService.AdminRole);

    public string ScheduleDescription => backupService.IntervalHours > 0
        ? $"Every {backupService.IntervalHours} hours, keeping the newest {backupService.RetainCount}"
        : "Automatic backups are off";

    // Lists what everyone may use, so a handler added later is for admins until it is named here.
    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (!IsAdmin && context.HandlerMethod?.Name is not (null or "" or "ExportCsv" or "ImportCsv" or "DeleteAllWeights"))
        {
            context.Result = Forbid();
        }
    }

    public void OnGet()
    {
        LoadBackups();
    }

    public IActionResult OnGetDownload(string? name)
    {
        return backupService.FindPath(name) is { } path
            ? PhysicalFile(path, "application/vnd.sqlite3", name)
            : NotFound();
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await backupService.CreateAsync(BackupKind.Manual, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Manual backup failed.");
            ModelState.AddModelError(string.Empty, "The backup could not be written. Check free space and folder permissions.");
            LoadBackups();
            return Page();
        }

        StatusMessage = "Backup created.";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete(string? name)
    {
        if (!backupService.Delete(name))
        {
            return NotFound();
        }

        StatusMessage = "Backup deleted.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnGetExportCsvAsync(CancellationToken cancellationToken)
    {
        var today = await localDateProvider.GetTodayAsync(cancellationToken);
        var csv = await weightDataService.ExportCsvAsync(cancellationToken);
        var fileName = $"weighttracker-weights-{today:yyyyMMdd}.csv";

        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", fileName);
    }

    public async Task<IActionResult> OnPostImportCsvAsync(CancellationToken cancellationToken)
    {
        if (ImportFile is null || ImportFile.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "Choose a CSV file to import.");
            LoadBackups();
            return Page();
        }

        using var reader = new StreamReader(ImportFile.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var csv = await reader.ReadToEndAsync(cancellationToken);
        var result = await weightDataService.ImportCsvAsync(csv, cancellationToken);
        if (!result.Success)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            LoadBackups();
            return Page();
        }

        StatusMessage = $"Imported {result.InsertedCount + result.UpdatedCount} entries.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAllWeightsAsync(CancellationToken cancellationToken)
    {
        var result = await weightDataService.DeleteAllWeightsAsync(DeleteAllConfirmation, cancellationToken);
        if (!result.Success)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            LoadBackups();
            return Page();
        }

        StatusMessage = $"Deleted {result.DeletedCount} entries.";
        return RedirectToPage();
    }

    private void LoadBackups()
    {
        if (IsAdmin)
        {
            Backups = backupService.List();
        }
    }

    public static string KindLabel(BackupKind kind) => kind switch
    {
        BackupKind.Auto => "Automatic",
        BackupKind.Upgrade => "Before upgrade",
        _ => "Manual"
    };
}
