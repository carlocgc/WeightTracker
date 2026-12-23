using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WeightTracker.Web.Pages;

/// <summary>Shown for exceptions, and for any other failed request that has no page of its own.</summary>
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel : PageModel
{
    public string RequestId => Activity.Current?.Id ?? HttpContext.TraceIdentifier;

    public bool ShowRequestId => Response.StatusCode == StatusCodes.Status500InternalServerError;

    public (string Title, string Detail) Describe() => Response.StatusCode switch
    {
        StatusCodes.Status400BadRequest => ("That didn't work", "The page may have been open too long. Go back, reload it and try again."),
        StatusCodes.Status403Forbidden => ("Not allowed", "Your account can't open this page."),
        StatusCodes.Status404NotFound => ("Page not found", "It may have been deleted, or the address may be wrong."),
        StatusCodes.Status429TooManyRequests => ("Too many attempts", "Wait a minute, then try again."),
        _ => ("Something went wrong", "Try again. If it keeps happening, the app's log has the details."),
    };
}
