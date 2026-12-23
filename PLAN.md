# Plan: backups, accounts, metrics and workouts

Five stacked milestones. Each is one branch and one PR into `development`, stacked on the one before it,
so merge them in order. Nothing merges until the owner has tested it.

## Decisions

- **No new packages.** Cookie auth, `PasswordHasher<T>` and rate limiting all ship in the ASP.NET Core shared framework.
- **EF Core migrations replace `EnsureCreated`.** `EnsureCreated` never alters an existing database. Databases made
  before migrations are adopted by recording `InitialCreate` as already applied.
- **A backup is written before migrating** any existing database.
- **Backups cover the whole database**, so they are admin-only once accounts exist.
- **User 1 is seeded without a password.** Existing data belongs to that user, and the first visit sets the name and password.
- **Per-user data is isolated by EF global query filters**, not by remembering a `Where` in every query.
- **Exercise catalogue and templates live in code**, referenced by a stable slug.
- **Demonstrations are original animated SVGs.** The free-exercise-db photos have unclear copyright and this repo is public.
- **Workout weights are stored in kg** like body weights, and shown in the user's unit.

## Milestones

### M1 Database backups: `feature/database-backups`
- [x] `Migrations/InitialCreate` matching the current schema; `DatabaseInitializer` adopts, backs up, then migrates.
- [x] `BackupService`: create (`VACUUM INTO`), list, open, delete, prune. `BackupScheduler` hosted service.
- [x] `/Backups` page and app navigation.
- Accept: a pre-migration database starts with its rows intact and a pre-upgrade backup; automatic backups are pruned
  to the retention count, manual ones never are; file names outside the backup list return 404.

### M2 Accounts: `feature/user-accounts`
- [x] `User`, `ICurrentUser`, `UserService`; `UserId` on weights and settings; query filters.
- [x] `/Setup`, `/Login`, `/Logout`, `/Users` (admin), `/Settings` (unit, week start, time zone, password).
- Accept: every page needs a login except setup, login and error; one user can't read or change another's data;
  deleting a user or changing a password ends their sessions; existing weights belong to the first admin.

### M3 Metrics: `feature/more-metrics`
- [x] `/Stats`: 28-day pace, streaks, consistency, BMI (optional height), yearly change; monthly, pace and weekday charts.
- Accept: calculations are unit-tested, including empty and single-entry data.
- Goal progress was dropped: no start weight is stored per goal, and the dashboard already shows the gap and forecast.

### M4 Exercises and routines: `feature/workout-routines`
- [x] `ExerciseCatalog` with cues and an animation each; `/Exercises`.
- [x] `Routine`, `RoutineExercise`; `/Routines` with create, edit, delete and start from a template.
- Accept: every catalogue exercise has a valid animation; every template uses known exercises.

### M5 Workout log: `feature/workout-log`
- [x] `Workout`, `WorkoutSet`; start from a routine, log sets, see last session and previous weeks' max.
- [x] Per-exercise progress: weekly max, estimated 1RM, personal best.
- Accept: weekly max uses the user's week start; the workout being logged is not its own comparison.
- Decisions: only sets ticked as done count. A blank weight means bodyweight for bodyweight exercises and is rejected on a finished set otherwise. One-rep max uses Epley, for sets of up to 12 reps. Autosave sends only the changed set, so a stale tab or one bad value cannot undo or block other sets.

### M6 Touch input and recent PBs: `feature/workout-touch-input`
- [x] Show the last three personal bests per exercise in the workout log, in place of the last four weeks' max.
- [x] Large plus and minus buttons and Done toggle; a changed weight carries to the sets still to do that had the same weight.
- Decisions: no weekly plan; you pick a routine on the day. A personal best is a set no earlier session matched for both weight and reps.

### M7 Cardio: `feature/cardio`
- [x] Treadmill, assault bike, stair master, rowing machine, elliptical and ski machine, with animations and a template.
- [x] Log minutes, distance and calories; show best and recent sessions and weekly totals.
- Decisions: distance is stored in km and shown in miles when the unit is lb. A routine's `Reps` holds minutes for cardio. The stair master has no distance.

### M8 Delete sets: `feature/delete-sets`
- [x] Delete button on each set. Finished sets ask first. Deleting an exercise's last set removes it from the workout.

### M9 Mobile bottom bar: `feature/mobile-nav`
- [x] Below 900px the top bar becomes a bottom bar with icons: Dashboard, Stats, Workouts, Routines and More. More is a native popover.

### M10 Back to workout: `feature/progress-back`
- [x] Progress opened from a workout links back to that exercise in it. A test covers progress surviving routine deletion.

### M11 Amber undone sets: `feature/undone-amber`
- [x] Sets that aren't done have an amber set number and Done button, so it's clear they still need ticking.

### M12 Reach past workouts: `feature/past-workouts`
- [x] Progress lists every session of an exercise with a link to its workout. Workouts has Show older below the latest 30.

### M13 Clear workout date: `feature/workout-date`
- [x] The date is plain text with a Change button, and moves only on Save date. PBs and last time then refresh.

### M14 Demo data: `feature/demo-data`
- [x] The IIS Express profile uses its own database, filled with made-up weights and workouts. Development only, and only when that database is empty.

### M15 Exercise list: `feature/exercise-list`
- [x] The Progress list on Workouts matches Recent workouts: name, last week and best, with a View button.

### M16 Demonstration first: `feature/progress-demo-top`
- [x] The animation and tips are at the top of an exercise's Progress page. From 900px they take the left third, with the key figures beside them.

### M17 Routine layout: `feature/routine-layout`
- [x] Routine buttons always sit under the text on phones and beside it on wider screens. Template buttons are always on the right.

### M18 Active routines: `feature/active-routines`
- [x] Routines can be set active or inactive. Workouts offers only active ones. Existing and new routines are active.

### M19 App icon: `feature/app-icon`
- [x] SVG icon for the browser tab, with a PNG for phone home screens and Unraid's container list, and an ICO fallback.

### M20 More exercises: `feature/more-exercises`
- [x] 18 more exercises, including decline and incline presses, flies, chin-ups, upright rows, face pulls and more leg and arm machines.
- Planks, carries and shrugs followed in M24 and M25.

### M21 Login hardening: `feature/login-hardening`
- [x] Login attempts are limited per user name as well as per address, so spreading them over many addresses doesn't help.
- [x] Creating the admin account needs a code from the log, except in Development.
- Decision: the limit is temporary and in memory, so nobody can be locked out for good.

### M22 Browser and cookie security: `feature/security-headers`
- [x] A content security policy blocks scripts that aren't the app's own. Inline scripts need `nonce="@HttpContext.Items[SecurityHeaders.Nonce]"`, and inline handlers such as `onclick` don't run: use `data-confirm` or `site.js`.
- [x] `RequireHttps=true` refuses plain HTTP and marks every cookie secure.
- [x] README explains how to expose the app.

### M23 Exercise picker: `feature/exercise-picker`
- [x] Routines and workouts choose an exercise from a searchable list with muscle group buttons. The Exercises page has the same filter.

### M24 Timed exercises: `feature/timed-exercises`
- [x] Holds and carries are logged in seconds, with optional added weight: plank, wall sit, dead hang and farmer's carry.
- Decision: seconds are stored in the reps column, so there is no database change, and a longer hold counts as a personal best the way more reps do.

### M25 Full exercise library: `feature/exercise-library`
- [x] 213 exercises in 16 muscle groups, including abductors, adductors, single-leg and single-arm variants, sumo squats, shrugs, Olympic lifts and more cardio.
- [x] The figure can now lean, move each side on its own, shrug, jump, bend its wrists, and use kettlebells and side cables.
- Decision: the gaps came from comparing with [free-exercise-db](https://github.com/yuhonas/free-exercise-db) (public domain list). None of its text or pictures are used, because the pictures have no clear licence.
- Exercises are stored by slug, so never rename or remove one.
- To add one: copy a similar entry in `ExerciseCatalog.cs`, then check it on the Exercises page. The tests catch limbs that leave the frame or turn the long way round, but not feet below the floor.

### M26 More templates: `feature/routine-templates`
- [x] Body part, well-known and celebrity templates, in groups that open with a tap.
- Celebrity workouts come from published accounts, and their descriptions say which. Sets that change reps or go to failure use one middle number, because a template holds one rep count per exercise.
- Skipped: Brie Larson, because the full versions found were journalists' recreations. Supersets and drop sets, because the workout log has no way to show them.
- Sources: [Golden Six](https://www.fitnessandpower.com/training/workout-routines/arnold-schwarzenegger-golden-six), [Arnold chest and back](https://www.t3.com/news/arnold-schwarzenegger-shares-his-golden-era-chest-and-back-workout-and-its-insane), [Reg Park](https://gymtalk.com/?p=8510), [The Rock](https://exercisewithstyle.com/dwayne-johnson-workout-routine/), [Hemsworth](https://www.aol.com/news/chris-hemsworth-trainer-reveals-exact-121941023.html), [Bruce Lee](https://www.thebioneer.com/bruce-lee-training-routines/), [German Volume](https://barbend.com/german-volume-training/), [Murph](https://www.crossfit.com/heroes).

### M27 Exercise cards: `feature/exercise-cards`
- [x] The Progress list on Workouts is a grid of cards with a small animation. The whole card opens the exercise.

### M28 Women's celebrity workouts: `feature/womens-celebrity-workouts`
- [x] Kim Kardashian, Gal Gadot, Jennifer Lopez, Jessica Biel, Jessica Alba and Carrie Underwood, on the same terms as M26.
- Skipped: Brie Larson, whose published numbers come from a YouTuber. Florence Pugh, Scarlett Johansson, Marilyn Monroe and Kate Upton, because no complete sets and reps were found.
- Sources: [Kardashian](https://www.girlfriend.com.au/kim-kardashian-butt-workout), [Gadot](https://www.t3.com/how-to/gal-gadots-wonder-woman-1984-arm-workout), [Lopez](https://www.tomsguide.com/news/i-just-tried-jlos-ab-workout-for-a-week-heres-what-happened), [Biel](https://www.tomsguide.com/wellness/workouts/i-tried-the-4-move-dumbbell-workout-jessica-biel-never-skips-for-full-body-strength-heres-what-happened), [Alba](https://www.tomsguide.com/news/i-just-did-jessica-albas-full-body-workout-and-its-no-joke), [Underwood](https://www.tomsguide.com/news/carrie-underwood-leg-workout).

### M29 Routine editor: `feature/routine-editor`
- [x] Each exercise is a card with its animation and the same large plus and minus buttons as the workout log. Save stays in view.

### M30 Demonstrations in the picker: `feature/picker-demonstrations`
- [x] The exercise picker shows each animation, replacing a link that left the routine editor. Leaving with unsaved changes warns first.

### M31 Exercise headings: `feature/exercise-headings`
- [x] Body part headings on the Exercises page are larger, with an accent bar.

### M32 Weight data on Backups: `feature/data-on-backups`
- [x] Weight CSV import, export and delete-all moved from the dashboard to Backups, which everyone can now open. Database backups stay admin-only: `BackupsModel` refuses any handler not listed for everyone.

### M33 Public routines: `feature/public-routines`
- [x] `Routine.IsPublic`, off by default. Others see a public routine with its owner's name and can only copy it. Copies are private and independent.

### M34 Workout stats: `feature/workout-stats`
- [x] Stats has Weight (`/Stats`) and Workouts (`/Stats/Workouts`) tabs.
- [x] Muscle map: `MuscleMap` lists each exercise's main (1 set) and helping (half a set) muscles, and a test fails if a new exercise is missing. Red is under 5 sets a week, amber 5 to 10, green 10 or more, averaged since the first workout if that is later than the period's start.

### M35 Page headers: `feature/page-headers`
- [x] Every page uses `_PageTitle`: the logo, the section and one title size.

### M36 Fixes from testing: `feature/qa-fixes`
- [x] Weights: a typed decimal comma becomes a point, and the server refuses commas instead of reading 83,4 as 834. Entries and goals must be 0.1 to 1000 kg, and dates 1900 or later.
- [x] Today's weight can be deleted. After a rejected weight, the dialog stays on the day being edited.
- [x] Logout ends the session on the server (`EndedSessions` table, cleared as cookies expire).
- [x] Failed requests with no page of their own show the error page.
- [x] The menu highlights the section a sub-page belongs to, and set numbers fit at 320 px.

## How to test

`dotnet test WeightTracker.sln`, then run the web project and follow the PR's checklist.
Migrations are created with `dotnet ef migrations add <Name> --project src/WeightTracker.Web` (`dotnet-ef` 10.x).
