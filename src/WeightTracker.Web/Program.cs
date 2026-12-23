using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using WeightTracker.Web;
using WeightTracker.Web.Data;
using WeightTracker.Web.Pages;
using WeightTracker.Web.Services;

// Number inputs always post a dot, which a comma-decimal server locale would misread (82.5 as 825).
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AllowAnonymousToPage("/Login");
    options.Conventions.AllowAnonymousToPage("/Setup");
    options.Conventions.AllowAnonymousToPage("/Error");
    options.Conventions.AuthorizePage("/Users", UserService.AdminRole);
}).AddMvcOptions(options => options.ModelBinderProviders.Insert(0, new PlainDecimalModelBinderProvider()));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "WeightTracker.Auth";
        options.LoginPath = "/Login";
        options.ExpireTimeSpan = UserService.SessionLifetime;
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            var userService = context.HttpContext.RequestServices.GetRequiredService<UserService>();
            var isValid = int.TryParse(
                    context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier),
                    CultureInfo.InvariantCulture,
                    out var userId)
                && await userService.IsSessionValidAsync(
                    userId,
                    context.Principal.FindFirstValue(UserService.StampClaim),
                    context.Principal.FindFirstValue(UserService.SessionClaim),
                    context.HttpContext.RequestAborted);
            if (!isValid)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        };
    });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(UserService.AdminRole, policy => policy.RequireRole(UserService.AdminRole));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // shortcut: behind a reverse proxy everyone shares one address, so the limit is shared too. Forward client IPs if that bites.
    options.AddPolicy(LoginModel.RateLimitPolicy, context => HttpMethods.IsPost(context.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter("reads"));
});
builder.Services.AddHttpContextAccessor();
var connectionString = builder.Configuration["ConnectionStrings:WeightTracker"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("The ConnectionStrings:WeightTracker connection string is required.");
}

connectionString = DatabaseInitializer.NormalizeSqliteConnectionString(connectionString, builder.Environment.ContentRootPath);
var dataProtectionKeyDirectory = DataProtectionKeyDirectory.Resolve(
    builder.Configuration["DataProtection:KeysPath"],
    connectionString,
    builder.Environment.ContentRootPath);
Directory.CreateDirectory(dataProtectionKeyDirectory.FullName);
builder.Services.AddDataProtection()
    .SetApplicationName("WeightTracker")
    .PersistKeysToFileSystem(dataProtectionKeyDirectory);
builder.Services.AddDbContext<WeightTrackerDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddSingleton<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<UserService>();
builder.Services.AddSingleton<LoginLimiter>();
builder.Services.AddSingleton<SetupCode>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddSingleton<IClock, WeightTracker.Web.Services.SystemClock>();
builder.Services.AddScoped<ILocalDateProvider, LocalDateProvider>();
builder.Services.AddScoped<WeightEntryService>();
builder.Services.AddScoped<WeightDataService>();
builder.Services.AddScoped<MetricsService>();
builder.Services.AddScoped<RoutineService>();
builder.Services.AddScoped<WorkoutService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddHostedService<BackupScheduler>();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseSecurityHeaders();
var requireHttps = app.Configuration.GetValue<bool>("RequireHttps");
if (requireHttps)
{
    app.Use(async (context, next) =>
    {
        if (context.Request.IsHttps)
        {
            await next();
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("This app accepts HTTPS only. Behind a proxy, set ASPNETCORE_FORWARDEDHEADERS_ENABLED=true.");
    });
}

app.UseCookiePolicy(new CookiePolicyOptions
{
    Secure = requireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest,
});
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Missing and refused pages would otherwise be blank.
app.UseStatusCodePagesWithReExecute("/Error");
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapRazorPages();

await DatabaseInitializer.InitializeAsync(app.Services);
if (!app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    if (await scope.ServiceProvider.GetRequiredService<UserService>().IsSetupRequiredAsync())
    {
        app.Logger.LogWarning(
            "Setup code: {SetupCode}. Enter it on the setup page to create the admin account.",
            app.Services.GetRequiredService<SetupCode>().Value);
    }
}

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("DemoData"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DemoData.SeedAsync(
        scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>(),
        DateOnly.FromDateTime(DateTime.Now));
}

app.Run();

public partial class Program;
