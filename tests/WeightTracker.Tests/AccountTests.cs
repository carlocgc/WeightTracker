using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Tests;

public sealed class AccountTests
{
    private const string Password = "correct horse";

    [Theory]
    [InlineData("/")]
    [InlineData("/Settings")]
    [InlineData("/Users")]
    [InlineData("/Backups")]
    [InlineData("/Backups?handler=ExportCsv")]
    public async Task Pages_SendAnonymousVisitorsToLogin(string path)
    {
        await using var app = new AccountTestApp();

        var response = await app.Browser().GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Login", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Setup_CreatesAdminOnceAndSignsIn()
    {
        await using var app = new AccountTestApp();
        var admin = app.Browser();

        Assert.Equal("/Setup", (await admin.GetAsync("/Login")).Headers.Location!.OriginalString);
        await app.SetUpAdminAsync(admin);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Users")).StatusCode);
        Assert.Equal("/Login", (await app.Browser().GetAsync("/Setup")).Headers.Location!.OriginalString);

        using var scope = app.Services.CreateScope();
        var again = await scope.ServiceProvider.GetRequiredService<UserService>().CompleteSetupAsync("intruder", Password);
        Assert.NotNull(again.Error);
    }

    [Fact]
    public async Task Login_RejectsWrongPasswordAndIgnoresExternalReturnUrl()
    {
        await using var app = new AccountTestApp();
        await app.SetUpAdminAsync(app.Browser());
        var browser = app.Browser();

        var wrong = await app.PostAsync(browser, "/Login", "/Login", ("UserName", "owner"), ("Password", "not the password"));
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode);

        var right = await app.PostAsync(
            browser, "/Login", "/Login", ("UserName", "OWNER"), ("Password", Password), ("ReturnUrl", "https://example.com/"));
        Assert.Equal("/", right.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Setup_NeedsTheLoggedCodeOutsideDevelopment()
    {
        using var app = new AccountTestApp();
        using var production = app.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var browser = production.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Task<HttpResponseMessage> SetUpAsync(string code) => app.PostAsync(browser, "/Setup", "/Setup",
            ("Code", code), ("UserName", "owner"), ("Password", Password), ("ConfirmPassword", Password));

        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync("")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync("ABCDEFGHJKMN")).StatusCode);
        Assert.Contains("Create the admin account", await browser.GetStringAsync("/Setup"));

        var code = production.Services.GetRequiredService<SetupCode>().Value;
        Assert.Equal(HttpStatusCode.Redirect, (await SetUpAsync($" {code.ToLowerInvariant()} ")).StatusCode);
    }

    [Fact]
    public void LoginLimiter_LimitsEachNameSeparately()
    {
        using var limiter = new LoginLimiter();

        Assert.All(Enumerable.Range(0, LoginLimiter.MaximumAttempts), _ => Assert.True(limiter.TryAttempt("Owner")));
        Assert.False(limiter.TryAttempt(" owner "));
        Assert.True(limiter.TryAttempt("sam"));
    }

    [Fact]
    public async Task Pages_OnlyUseScriptsTheSecurityPolicyAllows()
    {
        using var app = new AccountTestApp();
        using var browser = app.Browser();
        await app.SetUpAdminAsync(browser);
        var created = await app.PostAsync(browser, "/Workouts", "/Workouts?handler=Start");
        await app.PostAsync(browser, "/Backups", "/Backups?handler=Create");
        await app.PostAsync(browser, "/Routines", "/Routines?handler=Template&slug=" + RoutineTemplates.All[0].Slug);

        foreach (var path in new[]
        {
            "/", "/Stats", "/Stats/Workouts", "/Stats/Workouts?days=5", "/Workouts", created.Headers.Location!.OriginalString, "/Progress/bench-press", "/Routines", "/RoutineEdit", "/RoutineEdit/1",
            "/Exercises", "/Settings", "/Users", "/Backups", "/Error",
        })
        {
            var response = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            var nonce = Regex.Match(response.Headers.GetValues("Content-Security-Policy").Single(), "'nonce-([^']+)'").Groups[1].Value;

            var html = await response.Content.ReadAsStringAsync();
            Assert.DoesNotMatch("<[^>]+\\s(on[a-z]+|style)=\"", html);
            Assert.All(Regex.Matches(html, "<script(?![^>]*\\ssrc=)[^>]*>"), script =>
                Assert.Contains($"nonce=\"{nonce}\"", WebUtility.HtmlDecode(script.Value)));
        }
    }

    [Fact]
    public async Task ExerciseDemo_ReturnsOneAnimation()
    {
        using var app = new AccountTestApp();
        using var browser = app.Browser();
        await app.SetUpAdminAsync(browser);

        Assert.StartsWith("<svg", await browser.GetStringAsync("/Exercises?handler=Demo&slug=plank"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Exercises?handler=Demo&slug=unknown")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/Exercises?handler=Demo")).StatusCode);
    }

    [Fact]
    public async Task RequireHttps_RefusesHttpAndSecuresCookies()
    {
        using var app = new AccountTestApp();
        using var strict = app.WithWebHostBuilder(builder => builder.UseSetting("RequireHttps", "true"));
        using var http = strict.CreateClient();
        using var https = strict.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/Setup")).StatusCode);
        Assert.All((await https.GetAsync("/Setup")).Headers.GetValues("Set-Cookie"), cookie => Assert.Contains("; secure", cookie));
        Assert.All((await app.SetUpAdminAsync(https)).Headers.GetValues("Set-Cookie"), cookie => Assert.Contains("; secure", cookie));
    }

    [Fact]
    public async Task Login_IsRateLimited()
    {
        await using var app = new AccountTestApp();
        await app.SetUpAdminAsync(app.Browser());
        var browser = app.Browser();

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 11; attempt++)
        {
            statuses.Add((await app.PostAsync(browser, "/Login", "/Login", ("UserName", "owner"), ("Password", "wrong wrong"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Login")).StatusCode);
    }

    [Fact]
    public async Task Users_CannotSeeOrChangeEachOthersData()
    {
        await using var app = new AccountTestApp();
        var admin = app.Browser();
        await app.SetUpAdminAsync(admin);
        var today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");
        await app.PostAsync(admin, "/", "/", ("EntryDate", today), ("Weight", "91.23"));
        var other = await app.AddAndSignInUserAsync("sam");

        Assert.DoesNotContain("91.23", await other.GetStringAsync("/"));
        Assert.Equal("entry_date,weight_kg,note\n", await other.GetStringAsync("/Backups?handler=ExportCsv"));

        await app.PostAsync(other, "/", "/", ("EntryDate", today), ("Weight", "60.5"));
        await app.PostAsync(other, "/", "/?handler=Goal", ("GoalWeight", "58.5"));
        await app.PostAsync(other, "/Backups", "/Backups?handler=DeleteAllWeights", ("DeleteAllConfirmation", "DELETE"));

        Assert.Contains(",91.230,", await admin.GetStringAsync("/Backups?handler=ExportCsv"));
        Assert.DoesNotContain("58.5", await admin.GetStringAsync("/"));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>();
        Assert.Equal([1, 2], await db.AppSettings.IgnoreQueryFilters().Select(item => item.UserId).Order().ToListAsync());
    }

    [Fact]
    public async Task NonAdmins_CannotOpenAdminPages()
    {
        await using var app = new AccountTestApp();
        await app.SetUpAdminAsync(app.Browser());
        var other = await app.AddAndSignInUserAsync("sam");

        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/Users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.PostAsync(other, "/", "/Users?handler=Delete&id=1")).StatusCode);
        Assert.DoesNotContain("/Users", await other.GetStringAsync("/"));
    }

    [Fact]
    public async Task NonAdmins_SeeOnlyTheirWeightDataOnBackups()
    {
        await using var app = new AccountTestApp();
        var admin = app.Browser();
        await app.SetUpAdminAsync(admin);
        var other = await app.AddAndSignInUserAsync("sam");

        var html = await other.GetStringAsync("/Backups");
        Assert.Contains("name=\"ImportFile\"", html);
        Assert.DoesNotContain("aria-label=\"Backup files\"", html);
        Assert.DoesNotContain("handler=Create", html);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/Backups?handler=Download&name=any.db")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.PostAsync(other, "/Backups", "/Backups?handler=Create")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.PostAsync(other, "/Backups", "/Backups?handler=Delete", ("name", "any.db"))).StatusCode);
        Assert.Contains("aria-label=\"Backup files\"", await admin.GetStringAsync("/Backups"));
    }

    [Fact]
    public async Task DeletingUser_EndsTheirSessionAndRemovesTheirData()
    {
        await using var app = new AccountTestApp();
        var admin = app.Browser();
        await app.SetUpAdminAsync(admin);
        var other = await app.AddAndSignInUserAsync("sam");
        await app.PostAsync(other, "/", "/", ("EntryDate", "2026-01-01"), ("Weight", "60.5"));

        await app.PostAsync(admin, "/Users", "/Users?handler=Delete&id=2");

        Assert.Equal(HttpStatusCode.Redirect, (await other.GetAsync("/")).StatusCode);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>();
        Assert.Empty(await db.WeightEntries.IgnoreQueryFilters().ToListAsync());
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await app.PostAsync(admin, "/Users", "/Users?handler=Delete&id=1")).StatusCode);
    }

    [Fact]
    public async Task FirstAdmin_CannotBeDeletedByAnotherAdmin()
    {
        await using var app = new AccountTestApp();
        await app.SetUpAdminAsync(app.Browser());
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserService>();
        await users.CreateAsync("sam", Password, isAdmin: true);

        Assert.False(await users.DeleteAsync(User.FirstUserId));
        Assert.True(await users.DeleteAsync(2));
    }

    [Fact]
    public void Migrations_EachRunInOneTransaction()
    {
        using var fixture = new ServiceTestFixture();
        using var db = fixture.CreateDbContext();
        var migrator = db.GetService<IMigrator>();
        var from = Migration.InitialDatabase;

        foreach (var migration in db.Database.GetMigrations())
        {
            Assert.Single(Regex.Matches(migrator.GenerateScript(from, migration), @"^COMMIT;", RegexOptions.Multiline));
            from = migration;
        }
    }

    [Fact]
    public async Task ChangingPassword_KeepsThisSessionAndEndsOthers()
    {
        await using var app = new AccountTestApp();
        var phone = app.Browser();
        await app.SetUpAdminAsync(phone);
        var laptop = app.Browser();
        await app.PostAsync(laptop, "/Login", "/Login", ("UserName", "owner"), ("Password", Password));
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/")).StatusCode);

        await app.PostAsync(
            phone, "/Settings", "/Settings?handler=Password",
            ("CurrentPassword", Password), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));

        Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await laptop.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task LoggingOut_EndsOnlyThatSessionEvenForACopiedCookie()
    {
        await using var app = new AccountTestApp();
        var phone = app.Browser();
        await app.SetUpAdminAsync(phone);
        var laptop = app.Browser();
        var login = await app.PostAsync(laptop, "/Login", "/Login", ("UserName", "owner"), ("Password", Password));
        var thief = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        thief.DefaultRequestHeaders.Add(
            "Cookie",
            login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("WeightTracker.Auth=")).Split(';')[0]);
        Assert.Equal(HttpStatusCode.OK, (await thief.GetAsync("/Settings")).StatusCode);

        await app.PostAsync(laptop, "/Settings", "/Logout");

        Assert.Equal(HttpStatusCode.Redirect, (await thief.GetAsync("/Settings")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync("/Settings")).StatusCode);
    }

    [Theory]
    [InlineData("/nothing-here", HttpStatusCode.NotFound, "Page not found")]
    [InlineData("/WorkoutLog/999", HttpStatusCode.NotFound, "Page not found")]
    [InlineData("/Users", HttpStatusCode.Forbidden, "Not allowed")]
    public async Task FailedRequests_ShowAPage(string path, HttpStatusCode status, string title)
    {
        await using var app = new AccountTestApp();
        await app.SetUpAdminAsync(app.Browser());
        var member = await app.AddAndSignInUserAsync("member");

        var response = await member.GetAsync(path);

        Assert.Equal(status, response.StatusCode);
        Assert.Contains(title, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Settings_SavesPreferencesWithoutLosingGoal()
    {
        await using var app = new AccountTestApp();
        var admin = app.Browser();
        await app.SetUpAdminAsync(admin);
        await app.PostAsync(admin, "/", "/?handler=Goal", ("GoalWeight", "80"));

        await app.PostAsync(
            admin, "/Settings", "/Settings", ("HeightCm", "180.5"), ("DisplayUnit", "lb"), ("WeekStartsOn", "Sunday"), ("TimeZoneId", "Europe/London"));
        var rejected = await app.PostAsync(
            admin, "/Settings", "/Settings", ("DisplayUnit", "stone"), ("WeekStartsOn", "Monday"), ("TimeZoneId", "Nowhere"));

        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        using var scope = app.Services.CreateScope();
        var settings = await scope.ServiceProvider.GetRequiredService<WeightTrackerDbContext>()
            .AppSettings.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(("lb", DayOfWeek.Sunday, "Europe/London"), (settings.DisplayUnit, settings.WeekStartsOn, settings.TimeZoneId));
        Assert.Equal(80m, settings.GoalWeightKg);
        Assert.Equal(180.5m, settings.HeightCm);
        Assert.Contains("Record a weight", await admin.GetStringAsync("/Stats"));
        await app.PostAsync(admin, "/", "/", ("EntryDate", "2026-01-01"), ("Weight", "200"));
        Assert.Contains("id=\"monthlyChart\"", await admin.GetStringAsync("/Stats"));
    }

    private sealed class AccountTestApp : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        public AccountTestApp()
        {
            _connection.Open();
        }

        public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public Task<HttpResponseMessage> SetUpAdminAsync(HttpClient browser) =>
            PostAsync(browser, "/Setup", "/Setup", ("UserName", "owner"), ("Password", Password), ("ConfirmPassword", Password));

        public async Task<HttpClient> AddAndSignInUserAsync(string name)
        {
            using (var scope = Services.CreateScope())
            {
                Assert.Null((await scope.ServiceProvider.GetRequiredService<UserService>().CreateAsync(name, Password, false)).Error);
            }

            var browser = Browser();
            var response = await PostAsync(browser, "/Login", "/Login", ("UserName", name), ("Password", Password));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return browser;
        }

        public async Task<HttpResponseMessage> PostAsync(
            HttpClient browser,
            string formPath,
            string postPath,
            params (string Name, string Value)[] fields)
        {
            var html = await browser.GetStringAsync(formPath);
            var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"(?<token>[^\"]+)\"").Groups["token"].Value;
            var form = fields.ToDictionary(field => field.Name, field => field.Value);
            form["__RequestVerificationToken"] = token;
            return await browser.PostAsync(postPath, new FormUrlEncodedContent(form));
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting(
                "DataProtection:KeysPath",
                Path.Combine(Path.GetTempPath(), "weighttracker-tests", Guid.NewGuid().ToString("N"), "DataProtectionKeys"));
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<WeightTrackerDbContext>>();
                services.AddDbContext<WeightTrackerDbContext>(options => options.UseSqlite(_connection));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _connection.Dispose();
            }
        }
    }
}
