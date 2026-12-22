using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Data;
using WeightTracker.Web.Models;
using WeightTracker.Web.Workouts;

namespace WeightTracker.Web.Services;

public sealed record RoutineResult(Routine? Routine, string? Error);

public sealed record PublicRoutine(Routine Routine, string OwnerName);

public sealed class RoutineService(WeightTrackerDbContext db)
{
    public const int MaximumExercises = 20;
    public const int MaximumSets = 10;
    public const int MaximumReps = 100;
    public const int MaximumMinutes = 600;
    public const int MaximumSeconds = 3600;

    public Task<List<Routine>> ListAsync(CancellationToken cancellationToken = default) =>
        db.Routines
            .AsNoTracking()
            .Include(routine => routine.Exercises.OrderBy(exercise => exercise.Position))
            .OrderBy(routine => routine.Name)
            .ThenBy(routine => routine.Id)
            .ToListAsync(cancellationToken);

    public Task<Routine?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Routines
            .Include(routine => routine.Exercises.OrderBy(exercise => exercise.Position))
            .SingleOrDefaultAsync(routine => routine.Id == id, cancellationToken);

    /// <summary>Creates a routine when <paramref name="id"/> is null, otherwise replaces that routine's name and exercises.</summary>
    public async Task<RoutineResult> SaveAsync(
        int? id,
        string? name,
        IReadOnlyList<RoutineItem> items,
        CancellationToken cancellationToken = default)
    {
        if (Validate(name, items) is { } error)
        {
            return new RoutineResult(null, error);
        }

        Routine? routine;
        if (id is null)
        {
            routine = new Routine { Name = string.Empty };
            db.Routines.Add(routine);
        }
        else
        {
            routine = await GetAsync(id.Value, cancellationToken);
            if (routine is null)
            {
                return new RoutineResult(null, "That routine no longer exists.");
            }
        }

        routine.Name = name!.Trim();
        routine.Exercises.Clear();
        routine.Exercises.AddRange(items.Select((item, position) => new RoutineExercise
        {
            Position = position,
            ExerciseSlug = item.ExerciseSlug,
            Sets = item.Sets,
            Reps = item.Reps,
        }));
        await db.SaveChangesAsync(cancellationToken);

        return new RoutineResult(routine, null);
    }

    public async Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default) =>
        await db.Routines
            .Where(routine => routine.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(routine => routine.IsActive, isActive), cancellationToken) > 0;

    public async Task<bool> SetPublicAsync(int id, bool isPublic, CancellationToken cancellationToken = default) =>
        await db.Routines
            .Where(routine => routine.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(routine => routine.IsPublic, isPublic), cancellationToken) > 0;

    /// <summary>Routines that other users have made public.</summary>
    public async Task<IReadOnlyList<PublicRoutine>> ListPublicAsync(CancellationToken cancellationToken = default)
    {
        var routines = await OthersPublic().OrderBy(routine => routine.Name).ThenBy(routine => routine.Id).ToListAsync(cancellationToken);
        var owners = await db.Users.AsNoTracking().ToDictionaryAsync(user => user.Id, user => user.UserName, cancellationToken);
        return routines.Select(routine => new PublicRoutine(routine, owners[routine.UserId])).ToList();
    }

    /// <summary>Copies another user's public routine. The copy is private, and later changes to the original don't reach it.</summary>
    public async Task<Routine?> CopyPublicAsync(int id, CancellationToken cancellationToken = default)
    {
        var source = await OthersPublic().SingleOrDefaultAsync(routine => routine.Id == id, cancellationToken);
        return source is null
            ? null
            : (await SaveAsync(
                null,
                source.Name,
                source.Exercises.Select(item => new RoutineItem(item.ExerciseSlug, item.Sets, item.Reps)).ToList(),
                cancellationToken)).Routine;
    }

    // The only query that reads other users' routines, so it must keep the IsPublic check.
    private IQueryable<Routine> OthersPublic() =>
        db.Routines
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(routine => routine.IsPublic && routine.UserId != db.CurrentUserId)
            .Include(routine => routine.Exercises.OrderBy(exercise => exercise.Position));

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) =>
        await db.Routines.Where(routine => routine.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    private static string? Validate(string? name, IReadOnlyList<RoutineItem> items)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > Routine.MaximumNameLength)
        {
            return $"Enter a routine name of up to {Routine.MaximumNameLength} characters.";
        }

        if (items.Count is 0 or > MaximumExercises)
        {
            return $"Add from 1 to {MaximumExercises} exercises.";
        }

        if (items.Any(item => ExerciseCatalog.Find(item.ExerciseSlug) is null))
        {
            return "Choose each exercise from the list.";
        }

        if (items.DistinctBy(item => item.ExerciseSlug).Count() != items.Count)
        {
            return "Add each exercise only once.";
        }

        return items.Any(item => item.Sets is < 1 or > MaximumSets
                || item.Reps < 1
                || item.Reps > ExerciseCatalog.Find(item.ExerciseSlug)!.MaximumReps)
            ? $"Use 1 to {MaximumSets} sets and 1 to {MaximumReps} reps, or up to {MaximumMinutes} minutes for cardio."
            : null;
    }
}
