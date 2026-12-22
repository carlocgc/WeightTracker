using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Services;

public sealed class SetInput
{
    public int Id { get; set; }

    /// <summary>In the user's display unit.</summary>
    public decimal? Weight { get; set; }

    public int? Reps { get; set; }

    public decimal? Minutes { get; set; }

    /// <summary>In km or miles, following the user's display unit.</summary>
    public decimal? Distance { get; set; }

    public int? Calories { get; set; }

    public bool Done { get; set; }
}

public sealed class WorkoutService(
    WeightTrackerDbContext db,
    SettingsService settingsService,
    ILocalDateProvider localDateProvider)
{
    public const int MaximumWeightKg = 1000;
    private const int MaximumSetsPerExercise = 20;
    private const int MaximumDistance = 1000;
    private const int MaximumCalories = 10000;
    private const int MinimumYear = 1900;

    public Task<List<Workout>> ListRecentAsync(int count, CancellationToken cancellationToken = default) =>
        db.Workouts
            .AsNoTracking()
            .Include(workout => workout.Sets)
            .OrderByDescending(workout => workout.Date)
            .ThenByDescending(workout => workout.Id)
            .Take(count)
            .ToListAsync(cancellationToken);

    public Task<Workout?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Workouts
            .Include(workout => workout.Sets.OrderBy(set => set.Position).ThenBy(set => set.SetNumber))
            .SingleOrDefaultAsync(workout => workout.Id == id, cancellationToken);

    /// <summary>Starts a workout today with the routine's sets planned at the weights used last time.</summary>
    public async Task<Workout?> StartAsync(int? routineId, CancellationToken cancellationToken = default)
    {
        var workout = new Workout { Name = "Workout", Date = await localDateProvider.GetTodayAsync(cancellationToken) };
        if (routineId is not null)
        {
            var routine = await db.Routines.AsNoTracking()
                .Include(item => item.Exercises)
                .SingleOrDefaultAsync(item => item.Id == routineId, cancellationToken);
            if (routine is null)
            {
                return null;
            }

            workout.Name = routine.Name;
            foreach (var exercise in routine.Exercises.OrderBy(item => item.Position))
            {
                await PlanAsync(workout, exercise.ExerciseSlug, exercise.Position, exercise.Sets, exercise.Reps, cancellationToken);
            }
        }

        db.Workouts.Add(workout);
        await db.SaveChangesAsync(cancellationToken);
        return workout;
    }

    /// <summary>
    /// Saves the given sets, or nothing if any value is invalid. Sets left out, and a null date, stay as they are.
    /// Returns an error message, or null when saved.
    /// </summary>
    public async Task<string?> SaveAsync(
        int id,
        DateOnly? date,
        IReadOnlyList<SetInput> inputs,
        CancellationToken cancellationToken = default)
    {
        var workout = await GetAsync(id, cancellationToken);
        if (workout is null)
        {
            return "That workout no longer exists.";
        }

        if (date > await localDateProvider.GetTodayAsync(cancellationToken) || date?.Year < MinimumYear)
        {
            return $"Choose a date from {MinimumYear} up to today.";
        }

        var unit = (await settingsService.GetAsync(cancellationToken)).DisplayUnit;
        var changes = new List<(WorkoutSet Set, decimal? WeightKg, int Reps, bool IsDone)>();
        var cardioChanges = new List<(WorkoutSet Set, SetInput Input)>();
        foreach (var input in inputs)
        {
            var set = workout.Sets.SingleOrDefault(item => item.Id == input.Id);
            if (set is null)
            {
                return "That workout has changed. Reload the page.";
            }

            var exercise = ExerciseCatalog.Find(set.ExerciseSlug);
            if (exercise?.IsCardio == true)
            {
                if (ValidateCardio(input) is { } error)
                {
                    return error;
                }

                cardioChanges.Add((set, input));
                continue;
            }

            var weightKg = input.Weight switch
            {
                null => exercise?.IsBodyweight == true ? 0m : (decimal?)null,
                0 => 0m,
                < 0 or > MaximumWeightKg * 3 => -1m,
                _ => decimal.Round(WeightConversionService.ToKilograms(input.Weight.Value, unit), 3)
            };
            if (weightKg is < 0 or > MaximumWeightKg)
            {
                return $"Enter a weight from 0 to {WeightConversionService.Format(MaximumWeightKg, unit)}.";
            }

            var maximumReps = exercise?.MaximumReps ?? RoutineService.MaximumReps;
            if (input.Reps < 0 || input.Reps > maximumReps || (input.Done && input.Reps is null or 0))
            {
                return $"Enter 1 to {maximumReps} {(exercise?.IsTimed == true ? "seconds" : "reps")} for each finished set.";
            }

            if (input.Done && weightKg is null)
            {
                return "Enter a weight for each finished set.";
            }

            changes.Add((set, weightKg, input.Reps ?? 0, input.Done));
        }

        workout.Date = date ?? workout.Date;
        foreach (var (set, weightKg, reps, isDone) in changes)
        {
            (set.WeightKg, set.Reps, set.IsDone) = (weightKg, reps, isDone);
        }

        foreach (var (set, input) in cardioChanges)
        {
            set.Minutes = input.Minutes is { } minutes ? decimal.Round(minutes, 2) : null;
            set.DistanceKm = input.Distance > 0 ? decimal.Round(CardioFormat.ToKilometres(input.Distance.Value, unit), 3) : null;
            set.Calories = input.Calories > 0 ? input.Calories : null;
            set.IsDone = input.Done;
        }

        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    /// <summary>Adds one more set of an exercise, or plans three (one for cardio) when the workout doesn't have it yet.</summary>
    public async Task<bool> AddAsync(int id, string? slug, CancellationToken cancellationToken = default)
    {
        var workout = await GetAsync(id, cancellationToken);
        if (workout is null || ExerciseCatalog.Find(slug) is not { } exercise)
        {
            return false;
        }

        var last = workout.Sets.LastOrDefault(set => set.ExerciseSlug == slug);
        if (last is null)
        {
            var position = workout.Sets.Select(set => set.Position).DefaultIfEmpty(-1).Max() + 1;
            await PlanAsync(workout, slug!, position, exercise.DefaultSets, exercise.DefaultReps, cancellationToken);
        }
        else if (last.SetNumber < MaximumSetsPerExercise)
        {
            workout.Sets.Add(new WorkoutSet
            {
                ExerciseSlug = last.ExerciseSlug,
                Position = last.Position,
                SetNumber = last.SetNumber + 1,
                WeightKg = last.WeightKg,
                Reps = last.Reps,
                Minutes = last.Minutes,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Removes a set and renumbers the rest. Returns its exercise, or null when the set is already gone.</summary>
    public async Task<string?> RemoveSetAsync(int id, int setId, CancellationToken cancellationToken = default)
    {
        var workout = await GetAsync(id, cancellationToken);
        var removed = workout?.Sets.SingleOrDefault(set => set.Id == setId);
        if (removed is null)
        {
            return null;
        }

        workout!.Sets.Remove(removed);
        foreach (var later in workout.Sets.Where(set => set.ExerciseSlug == removed.ExerciseSlug && set.SetNumber > removed.SetNumber))
        {
            later.SetNumber--;
        }

        await db.SaveChangesAsync(cancellationToken);
        return removed.ExerciseSlug;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) =>
        await db.Workouts.Where(workout => workout.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    /// <summary>Finished sets for the given exercises, or all of them. Pass a workout to see only what came before it.</summary>
    public async Task<ILookup<string, PerformedSet>> GetPerformedSetsAsync(
        IReadOnlyCollection<string>? slugs = null,
        Workout? before = null,
        CancellationToken cancellationToken = default)
    {
        // shortcut: loads the user's whole history of these exercises, fine for years of training. SQLite can't compare decimals for MAX.
        var query =
            from workout in db.Workouts
            from set in workout.Sets
            where set.IsDone
            select new { workout, set };
        if (slugs is not null)
        {
            query = query.Where(item => slugs.Contains(item.set.ExerciseSlug));
        }

        if (before is not null)
        {
            query = query.Where(item => item.workout.Date < before.Date
                || (item.workout.Date == before.Date && item.workout.Id < before.Id));
        }

        var sets = await query
            .Select(item => new PerformedSet(
                item.workout.Id,
                item.workout.Date,
                item.set.ExerciseSlug,
                item.set.SetNumber,
                item.set.WeightKg ?? 0,
                item.set.Reps,
                item.set.Minutes,
                item.set.DistanceKm,
                item.set.Calories))
            .ToListAsync(cancellationToken);
        return sets.ToLookup(set => set.ExerciseSlug);
    }

    private static string? ValidateCardio(SetInput input)
    {
        if (input.Minutes is < 0 or > RoutineService.MaximumMinutes)
        {
            return $"Enter up to {RoutineService.MaximumMinutes} minutes.";
        }

        // Anything shorter would be stored as zero.
        if (input.Done && input.Minutes is null or < 0.01m)
        {
            return "Enter the minutes for each finished set.";
        }

        return input.Distance is < 0 or > MaximumDistance || input.Calories is < 0 or > MaximumCalories
            ? $"Enter a distance up to {MaximumDistance} and calories up to {MaximumCalories}."
            : null;
    }

    private async Task PlanAsync(
        Workout workout,
        string slug,
        int position,
        int sets,
        int reps,
        CancellationToken cancellationToken)
    {
        if (ExerciseCatalog.Find(slug)?.IsCardio == true)
        {
            workout.Sets.AddRange(Enumerable.Range(1, sets).Select(number => new WorkoutSet
            {
                ExerciseSlug = slug,
                Position = position,
                SetNumber = number,
                Minutes = reps,
            }));
            return;
        }

        var history = await GetPerformedSetsAsync([slug], cancellationToken: cancellationToken);
        var lastSession = new ExerciseProgress(history[slug], DayOfWeek.Monday).LastSession;
        for (var index = 0; index < sets; index++)
        {
            workout.Sets.Add(new WorkoutSet
            {
                ExerciseSlug = slug,
                Position = position,
                SetNumber = index + 1,
                WeightKg = lastSession.Count == 0 ? null : lastSession[Math.Min(index, lastSession.Count - 1)].WeightKg,
                Reps = reps,
            });
        }
    }
}
