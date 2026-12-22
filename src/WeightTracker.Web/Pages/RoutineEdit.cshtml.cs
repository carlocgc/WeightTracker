using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Pages;

public sealed class RoutineEditModel(RoutineService routineService) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public string? Name { get; set; }

    // Rows post repeated fields, so these three lists line up by position.
    [BindProperty]
    public List<string> Exercise { get; set; } = [];

    [BindProperty]
    public List<int> Sets { get; set; } = [];

    [BindProperty]
    public List<int> Reps { get; set; } = [];

    public IReadOnlyList<RoutineItem> Items { get; private set; } = [new(string.Empty, 3, 8)];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (Id is null)
        {
            return Page();
        }

        var routine = await routineService.GetAsync(Id.Value, cancellationToken);
        if (routine is null)
        {
            return NotFound();
        }

        Name = routine.Name;
        Items = routine.Exercises.Select(item => new RoutineItem(item.ExerciseSlug, item.Sets, item.Reps)).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        string? error;
        if (!ModelState.IsValid || Exercise.Count != Sets.Count || Exercise.Count != Reps.Count)
        {
            error = "Fill in the exercise, sets and reps or minutes on every row.";
        }
        else
        {
            var items = Exercise.Select((slug, index) => new RoutineItem(slug, Sets[index], Reps[index])).ToList();
            error = (await routineService.SaveAsync(Id, Name, items, cancellationToken)).Error;
            if (error is null)
            {
                return RedirectToPage("/Routines");
            }
        }

        ModelState.Clear();
        ModelState.AddModelError(string.Empty, error);
        Items = Exercise
            .Select((slug, index) => new RoutineItem(slug ?? string.Empty, Sets.ElementAtOrDefault(index), Reps.ElementAtOrDefault(index)))
            .ToList();
        return Page();
    }
}
