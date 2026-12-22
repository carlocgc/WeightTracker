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

    public IReadOnlyList<PublicRoutine> PublicRoutines { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        PublicRoutines = await routineService.ListPublicAsync(cancellationToken);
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

    public async Task<IActionResult> OnPostPublicAsync(int id, bool isPublic, CancellationToken cancellationToken)
    {
        if (!await routineService.SetPublicAsync(id, isPublic, cancellationToken))
        {
            return NotFound();
        }

        StatusMessage = isPublic
            ? "Shared. Everyone on this server can now see and copy this routine, with your name on it."
            : "No longer shared. Copies that others already made stay with them.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCopyAsync(int id, CancellationToken cancellationToken)
    {
        StatusMessage = await routineService.CopyPublicAsync(id, cancellationToken) is { } copy
            ? $"Added {copy.Name}. Edit it to suit you."
            : "That routine is no longer shared.";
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

    public static string Describe(string slug, int sets, int reps)
    {
        var exercise = ExerciseCatalog.Find(slug);
        return $"{exercise?.Name ?? slug} {sets}x{reps}{(exercise?.IsCardio == true ? " min" : exercise?.IsTimed == true ? " sec" : null)}";
    }
}
