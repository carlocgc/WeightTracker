using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class RoutinesModel(RoutineService routineService) : PageModel
{
    [TempData]
    public string? StatusMessage { get; set; }

    public IReadOnlyList<Routine> Routines { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Routines = await routineService.ListAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostTemplateAsync(string? slug, CancellationToken cancellationToken)
    {
        var template = RoutineTemplates.All.SingleOrDefault(item => item.Slug == slug);
        if (template is null)
        {
            return NotFound();
        }

        await routineService.SaveAsync(null, template.Name, template.Items, cancellationToken);
        StatusMessage = $"Added {template.Name}. Edit it to suit you.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        if (!await routineService.SetActiveAsync(id, isActive, cancellationToken))
        {
            return NotFound();
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await routineService.DeleteAsync(id, cancellationToken))
        {
            return NotFound();
        }

        StatusMessage = "Routine deleted.";
        return RedirectToPage();
    }
}
