using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Pages;

public sealed class BackupsModel(BackupService backupService, ILogger<BackupsModel> logger) : PageModel
{
    [TempData]
    public string? StatusMessage { get; set; }

    public IReadOnlyList<BackupFile> Backups { get; private set; } = [];

    public string ScheduleDescription => backupService.IntervalHours > 0
        ? $"Every {backupService.IntervalHours} hours, keeping the newest {backupService.RetainCount}"
        : "Automatic backups are off";

    public void OnGet()
    {
        Backups = backupService.List();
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
            Backups = backupService.List();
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

    public static string KindLabel(BackupKind kind) => kind switch
    {
        BackupKind.Auto => "Automatic",
        BackupKind.Upgrade => "Before upgrade",
        _ => "Manual"
    };
}
