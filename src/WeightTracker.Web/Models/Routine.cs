namespace WeightTracker.Web.Models;

public sealed class Routine : IUserOwned
{
    public const int MaximumNameLength = 80;

    public int Id { get; set; }

    public int UserId { get; set; }

    public required string Name { get; set; }

    /// <summary>Only active routines are offered when starting a workout.</summary>
    public bool IsActive { get; set; } = true;

    public List<RoutineExercise> Exercises { get; set; } = [];
}

public sealed class RoutineExercise
{
    public int Id { get; set; }

    public int RoutineId { get; set; }

    public int Position { get; set; }

    public required string ExerciseSlug { get; set; }

    public int Sets { get; set; }

    /// <summary>Minutes for cardio exercises.</summary>
    public int Reps { get; set; }
}
