namespace WeightTracker.Web.Workouts;

/// <param name="Reps">Minutes for cardio exercises.</param>
public sealed record RoutineItem(string ExerciseSlug, int Sets, int Reps);

public sealed record RoutineTemplate(string Slug, string Name, string Description, RoutineItem[] Items);

public static class RoutineTemplates
{
    public static IReadOnlyList<RoutineTemplate> All { get; } =
    [
        new("full-body-a", "Full body A", "Alternate with B, three days a week",
            [new("back-squat", 3, 8), new("bench-press", 3, 8), new("barbell-row", 3, 8), new("lateral-raise", 3, 12), new("crunch", 3, 15)]),
        new("full-body-b", "Full body B", "Alternate with A, three days a week",
            [new("romanian-deadlift", 3, 8), new("overhead-press", 3, 8), new("lat-pulldown", 3, 10), new("leg-press", 3, 10), new("dumbbell-curl", 3, 12)]),
        new("push", "Push", "Chest, shoulders and triceps",
            [new("bench-press", 4, 6), new("overhead-press", 3, 8), new("incline-bench-press", 3, 10), new("lateral-raise", 3, 15), new("triceps-pushdown", 3, 12)]),
        new("pull", "Pull", "Back and biceps",
            [new("deadlift", 3, 5), new("pull-up", 3, 8), new("seated-cable-row", 3, 10), new("barbell-curl", 3, 10), new("hammer-curl", 3, 12)]),
        new("legs", "Legs", "Quads, hamstrings, glutes and calves",
            [new("back-squat", 4, 6), new("romanian-deadlift", 3, 8), new("leg-press", 3, 10), new("leg-curl", 3, 12), new("calf-raise", 4, 15)]),
        new("upper", "Upper body", "Pair with Lower body, four days a week",
            [new("bench-press", 4, 6), new("barbell-row", 4, 6), new("dumbbell-shoulder-press", 3, 10), new("lat-pulldown", 3, 10), new("dumbbell-curl", 3, 12), new("overhead-triceps-extension", 3, 12)]),
        new("lower", "Lower body", "Pair with Upper body, four days a week",
            [new("back-squat", 4, 6), new("hip-thrust", 3, 8), new("bulgarian-split-squat", 3, 10), new("leg-curl", 3, 12), new("calf-raise", 4, 15), new("hanging-leg-raise", 3, 12)]),
        new("five-by-five-a", "5x5 A", "Heavy basics; alternate with B",
            [new("back-squat", 5, 5), new("bench-press", 5, 5), new("barbell-row", 5, 5)]),
        new("five-by-five-b", "5x5 B", "Heavy basics; alternate with A",
            [new("back-squat", 5, 5), new("overhead-press", 5, 5), new("deadlift", 1, 5)]),
        new("cardio", "Cardio", "Easy running, then a hard finish on the bike",
            [new("treadmill", 1, 20), new("assault-bike", 1, 10)]),
    ];
}
