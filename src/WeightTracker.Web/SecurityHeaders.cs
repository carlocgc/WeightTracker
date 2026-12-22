using System.Security.Cryptography;

namespace WeightTracker.Web;

public static class SecurityHeaders
{
    /// <summary>The <c>HttpContext.Items</c> key for the value every inline script needs in its nonce attribute.</summary>
    public const string Nonce = "csp-nonce";

    public static void UseSecurityHeaders(this WebApplication app)
    {
        var isDevelopment = app.Environment.IsDevelopment();

        // Visual Studio's hot reload and browser link connect to other local ports.
        var connect = isDevelopment ? "'self' http://localhost:* ws://localhost:* wss://localhost:*" : "'self'";

        app.Use(async (context, next) =>
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[Nonce] = nonce;

            // Set at the last moment, because the error handler clears headers set earlier.
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "same-origin";

                // The developer error page needs its own inline scripts and styles.
                if (!isDevelopment || context.Response.StatusCode != StatusCodes.Status500InternalServerError)
                {
                    headers.ContentSecurityPolicy =
                        $"default-src 'self'; script-src 'self' 'nonce-{nonce}' https://cdn.jsdelivr.net/npm/chart.js@4.5.1/; "
                        + $"img-src 'self' data:; connect-src {connect}; object-src 'none'; base-uri 'self'; "
                        + "form-action 'self'; frame-ancestors 'self'";
                }

                return Task.CompletedTask;
            });
            await next();
        });
    }
}
