namespace WeightTracker.Web.Models;

public sealed class Workout : IUserOwned
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>Copied from the routine, so history survives the routine being renamed or deleted.</summary>
    public required string Name { get; set; }

    public DateOnly Date { get; set; }

    public List<WorkoutSet> Sets { get; set; } = [];
}

public sealed class WorkoutSet
{
    public int Id { get; set; }

    public int WorkoutId { get; set; }

    public required string ExerciseSlug { get; set; }

    /// <summary>Order of the exercise within the workout.</summary>
    public int Position { get; set; }

    public int SetNumber { get; set; }

    /// <summary>Null until entered. For bodyweight exercises this is added weight.</summary>
    public decimal? WeightKg { get; set; }

    /// <summary>Zero for cardio.</summary>
    public int Reps { get; set; }

    /// <summary>Cardio only, like <see cref="DistanceKm"/> and <see cref="Calories"/>.</summary>
    public decimal? Minutes { get; set; }

    public decimal? DistanceKm { get; set; }

    public int? Calories { get; set; }

    /// <summary>Planned sets stay false and never count towards progress.</summary>
    public bool IsDone { get; set; }
}
