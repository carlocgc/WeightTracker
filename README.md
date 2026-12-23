<h1 align="center">WeightTracker</h1>

<p align="center">
  A self-hosted dashboard for recording daily body weight and reviewing weight trends.
</p>

<p align="center">
  <a href="https://github.com/carlocgc/WeightTracker/actions/workflows/pr-build.yml"><img alt="PR Build" src="https://github.com/carlocgc/WeightTracker/actions/workflows/pr-build.yml/badge.svg"></a>
  <a href="https://github.com/carlocgc/WeightTracker/actions/workflows/dev-image.yml"><img alt="Development Image" src="https://github.com/carlocgc/WeightTracker/actions/workflows/dev-image.yml/badge.svg"></a>
  <a href="https://github.com/carlocgc/WeightTracker/actions/workflows/release-docker.yml"><img alt="Release Docker Image" src="https://github.com/carlocgc/WeightTracker/actions/workflows/release-docker.yml/badge.svg"></a>
  <a href="https://github.com/carlocgc/WeightTracker/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/carlocgc/WeightTracker?sort=semver&label=latest"></a>
  <a href="https://hub.docker.com/r/carlocgc/weighttracker"><img alt="Docker Hub" src="https://img.shields.io/docker/pulls/carlocgc/weighttracker?logo=docker&label=Docker%20Hub"></a>
  <a href="https://dotnet.microsoft.com/"><img alt=".NET 10.0" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet"></a>
  <a href="https://learn.microsoft.com/aspnet/core/razor-pages/"><img alt="ASP.NET Core Razor Pages" src="https://img.shields.io/badge/ASP.NET%20Core-Razor%20Pages-512BD4"></a>
  <a href="https://sqlite.org/"><img alt="SQLite persistence" src="https://img.shields.io/badge/SQLite-persistence-003B57?logo=sqlite"></a>
</p>

<p align="center">
  <img alt="WeightTracker desktop dashboard" src="docs/assets/dashboard-desktop.png">
</p>

> **Warning**
> Do not forward a port from the internet straight to WeightTracker. It has had no independent security review and has no two-factor login. See [Exposing it to the internet](#exposing-it-to-the-internet).

## Features

- Daily weight entry with one record per calendar date.
- Goal tracking and trend charts.
- Recent history and aggregate metrics.
- Weight stats with pace, streaks, BMI, and monthly and day-of-week patterns.
- Workout stats for the last week, 30 days, 90 days or year: a front and back muscle map coloured by weekly sets, totals compared with the period before, week streak, new personal bests and weekly charts.
- Searchable library of over 200 exercises with animated demonstrations, including cardio and timed holds, and workout routines with templates. Set routines active or inactive to choose which ones you can start, or share one so other users of the server can copy it.
- Touch-friendly workout log that saves as you go and shows each exercise's recent personal bests and last session, plus weekly progress and estimated one-rep max.
- Cardio logged as minutes, distance and calories, with best sessions and weekly totals.
- CSV export/import for weight entries.
- Guarded delete-all flow for weight data.
- Separate password-protected accounts, each with its own data and settings.
- Automatic and manual database backups.
- SQLite persistence and Docker support.

## Data

Export, import and delete-all for weights are on the Backups page, which every user can open.

CSV export downloads recorded weights as `entry_date`, `weight_kg`, and `note` columns. CSV import accepts the same columns, validates the full file before writing, and updates existing entries by `entry_date`.

Delete all removes weight entries only and requires exact `DELETE` confirmation.

## Accounts

The first visit asks you to create the admin account. It needs the setup code, which the app writes to its log each time it starts until the account exists (`docker logs weighttracker`, or **Logs** in Unraid). Running in Development doesn't ask for one. Weights recorded before accounts existed belong to that account.

There is no public sign-up. Admins add users, set their passwords and delete them on the Users page. Deleting a user also deletes everything they recorded. The first admin can't be deleted. Admins can also download backups, which contain every user's data.

Logging out ends that session on the server, so a copy of its cookie stops working too. Other devices stay logged in; changing the password logs those out.

Login attempts are limited to 10 every 15 minutes per user name, from any address, and 10 a minute per address. Someone guessing at your user name can therefore stop you logging in for a while, but devices already logged in keep working, and restarting the app clears the limit. Behind a reverse proxy, all visitors share the proxy's address unless you forward client addresses.

If you serve the app over HTTPS through a proxy, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so login cookies are marked secure. Only do this when the app can be reached solely through that proxy.

If the first admin's password is lost and no other admin can reset it, stop the app, back up the database, and run this against it. The next visit then offers setup again, with a new code in the log:

```sql
UPDATE Users SET PasswordHash = '' WHERE Id = 1;
```

## Exposing it to the internet

Safest first:

1. Keep it private and connect through a VPN such as Tailscale or WireGuard.
2. Put it behind a proxy that has its own login, such as Cloudflare Tunnel with Cloudflare Access, or Authelia. That is also how to get two-factor login.

For the second option:

- Create the admin account first.
- Make the app reachable only through the proxy, and serve it over HTTPS.
- Set these variables:

| Environment variable | Value | Why |
| --- | --- | --- |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | Tells the app the visitor's address and that they used HTTPS |
| `RequireHttps` | `true` | Refuses plain HTTP, so login cookies never travel unencrypted |
| `AllowedHosts` | `weights.example.com` | Refuses requests for any other host name |

With `RequireHttps` or `AllowedHosts` set, opening the app by its local address stops working. Use the public address at home too.

## Backups

The app writes a full copy of the database every 24 hours and keeps the newest 14. On the Backups page, admins can create one on demand, and download or delete existing ones. Other users only see their own weight data there. Only automatic backups are pruned.

Before an upgrade changes the database schema, the app also writes a "Before upgrade" backup. Older releases cannot open an upgraded database, so restore that backup if you roll back.

Backups are stored in a `backups` folder beside the database (`/data/backups` in Docker). That protects against mistakes and bad upgrades, not a failed disk, so copy or download backups to another device too.

| Setting | Environment variable | Default |
| --- | --- | --- |
| Hours between automatic backups, `0` to turn off | `Backup__IntervalHours` | `24` |
| Automatic backups to keep | `Backup__RetainCount` | `14` |
| Folder | `Backup__Path` | `backups` beside the database |

To restore:

1. Stop the app.
2. Replace `weighttracker.db` with the backup file, renamed to `weighttracker.db`.
3. Delete `weighttracker.db-wal` and `weighttracker.db-shm` if they exist.
4. Start the app.

## Development

```powershell
dotnet restore WeightTracker.sln
dotnet build WeightTracker.sln
dotnet test WeightTracker.sln
```

The app applies EF Core migrations at startup. After changing the model, add one with the `dotnet-ef` tool:

```powershell
dotnet ef migrations add <Name> --project src/WeightTracker.Web
```

The IIS Express profile in Visual Studio uses its own database, `App_Data/Demo/weighttracker.db`, and fills it with made-up weights and workouts on first run. Create any account to see them. To start again with fresh dates, stop the app and delete the `App_Data/Demo` folder. The other profiles don't use it. To get demo data elsewhere, set `DemoData=true`; it works only in Development and only on an empty database.

## Docker

```powershell
docker compose up --build
```

The app is published locally at:

```text
http://localhost:18080
```

The container listens on internal HTTP port `8080` and stores SQLite data at `/data/weighttracker.db`. The compose file mounts a named volume at `/data` so local app data survives container recreation.

To run the published Docker Hub image directly:

```powershell
docker run --name weighttracker --rm -p 18080:8080 -v weighttracker-data:/data carlocgc/weighttracker:latest
```

### Unraid icon

The image carries an icon label for Unraid's container list. If your container was added with a template and shows a question mark, edit it, turn on Advanced View and set **Icon URL** to:

```text
https://raw.githubusercontent.com/carlocgc/WeightTracker/development/src/WeightTracker.Web/wwwroot/icon.png
```

The source is `icon.svg` in `src/WeightTracker.Web/wwwroot`. Unraid needs the PNG, so export `icon.png` and `favicon.ico` again if you change it.

## Development image

Every merge into `development` builds, tests, and publishes the result as `docker.io/carlocgc/weighttracker:dev`. The `dev` tag is overwritten on each merge and tracks the tip of `development`, so it carries no version history and is not a release. Use `latest` or a `vX.Y.Z` tag for anything you care about keeping.

```powershell
docker run --name weighttracker-dev --rm -p 18080:8080 -v weighttracker-dev-data:/data carlocgc/weighttracker:dev
```

It uses the same `DOCKERHUB_USERNAME` and `DOCKERHUB_TOKEN` secrets as the release workflow.

## Releases

Release tags must use `vX.Y.Z` format and point to a commit contained in `master`.

Pushing a matching tag creates a GitHub Release, attaches a self-contained `linux-x64` app zip, publishes `docker.io/carlocgc/weighttracker:vX.Y.Z`, and updates `docker.io/carlocgc/weighttracker:latest`.

Required release secrets:

```text
DOCKERHUB_USERNAME
DOCKERHUB_TOKEN
```

## Branches

- `master`: stable branch. Release tags are cut from here and publish `vX.Y.Z` and `latest`.
- `development`: integration branch. Merges here publish `dev`.
