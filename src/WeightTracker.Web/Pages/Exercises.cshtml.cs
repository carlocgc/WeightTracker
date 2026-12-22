using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class ExercisesModel : PageModel
{
    public void OnGet()
    {
    }

    /// <summary>One exercise's animation, for pages that add exercises without reloading.</summary>
    public IActionResult OnGetDemo(string? slug) =>
        slug is not null && ExerciseCatalog.Find(slug) is { } exercise
            ? Content(ExerciseAnimation.Render(exercise.Motion, exercise.Name), "image/svg+xml")
            : NotFound();
}
