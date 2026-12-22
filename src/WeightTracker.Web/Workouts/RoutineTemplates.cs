namespace WeightTracker.Web.Workouts;

/// <param name="Reps">Minutes for cardio exercises.</param>
public sealed record RoutineItem(string ExerciseSlug, int Sets, int Reps);

public sealed record RoutineTemplate(string Slug, string Group, string Name, string Description, RoutineItem[] Items);

public static class RoutineTemplates
{
    private const string Split = "Weekly splits";
    private const string BodyPart = "Body part focus";
    private const string Classic = "Well-known programmes";
    private const string Famous = "Celebrity workouts";

    public static IReadOnlyList<RoutineTemplate> All { get; } =
    [
        new("full-body-a", Split, "Full body A", "Alternate with B, three days a week",
            [new("back-squat", 3, 8), new("bench-press", 3, 8), new("barbell-row", 3, 8), new("lateral-raise", 3, 12), new("crunch", 3, 15)]),
        new("full-body-b", Split, "Full body B", "Alternate with A, three days a week",
            [new("romanian-deadlift", 3, 8), new("overhead-press", 3, 8), new("lat-pulldown", 3, 10), new("leg-press", 3, 10), new("dumbbell-curl", 3, 12)]),
        new("push", Split, "Push", "Chest, shoulders and triceps",
            [new("bench-press", 4, 6), new("overhead-press", 3, 8), new("incline-bench-press", 3, 10), new("lateral-raise", 3, 15), new("triceps-pushdown", 3, 12)]),
        new("pull", Split, "Pull", "Back and biceps",
            [new("deadlift", 3, 5), new("pull-up", 3, 8), new("seated-cable-row", 3, 10), new("barbell-curl", 3, 10), new("hammer-curl", 3, 12)]),
        new("legs", Split, "Legs", "Quads, hamstrings, glutes and calves",
            [new("back-squat", 4, 6), new("romanian-deadlift", 3, 8), new("leg-press", 3, 10), new("leg-curl", 3, 12), new("calf-raise", 4, 15)]),
        new("upper", Split, "Upper body", "Pair with Lower body, four days a week",
            [new("bench-press", 4, 6), new("barbell-row", 4, 6), new("dumbbell-shoulder-press", 3, 10), new("lat-pulldown", 3, 10), new("dumbbell-curl", 3, 12), new("overhead-triceps-extension", 3, 12)]),
        new("lower", Split, "Lower body", "Pair with Upper body, four days a week",
            [new("back-squat", 4, 6), new("hip-thrust", 3, 8), new("bulgarian-split-squat", 3, 10), new("leg-curl", 3, 12), new("calf-raise", 4, 15), new("hanging-leg-raise", 3, 12)]),
        new("cardio", Split, "Cardio", "Easy running, then a hard finish on the bike",
            [new("treadmill", 1, 20), new("assault-bike", 1, 10)]),
        new("focus-chest", BodyPart, "Chest", "Heavy press first, then fly",
            [new("bench-press", 4, 6), new("incline-dumbbell-press", 3, 10), new("dip", 3, 10), new("cable-crossover", 3, 15)]),
        new("focus-back", BodyPart, "Back", "Width and thickness",
            [new("pull-up", 4, 8), new("barbell-row", 4, 8), new("close-grip-pulldown", 3, 10), new("seated-cable-row", 3, 12), new("straight-arm-pulldown", 3, 15)]),
        new("focus-shoulders", BodyPart, "Shoulders", "Front, side and rear",
            [new("overhead-press", 4, 6), new("arnold-press", 3, 10), new("lateral-raise", 4, 15), new("rear-delt-fly", 3, 15), new("dumbbell-shrug", 3, 12)]),
        new("focus-arms", BodyPart, "Arms", "Biceps and triceps in turn",
            [new("close-grip-bench-press", 4, 8), new("barbell-curl", 4, 8), new("overhead-triceps-extension", 3, 12), new("incline-dumbbell-curl", 3, 12), new("rope-pushdown", 3, 15), new("hammer-curl", 3, 12)]),
        new("focus-quads", BodyPart, "Quads", "Front of the thighs",
            [new("front-squat", 4, 6), new("leg-press", 3, 10), new("walking-lunge", 3, 12), new("leg-extension", 3, 15)]),
        new("focus-hamstrings", BodyPart, "Hamstrings", "Back of the thighs",
            [new("romanian-deadlift", 4, 8), new("lying-leg-curl", 3, 10), new("single-leg-romanian-deadlift", 3, 10), new("leg-ball-curl", 3, 12)]),
        new("focus-glutes", BodyPart, "Glutes", "Thrust, squat and kick back",
            [new("hip-thrust", 4, 8), new("bulgarian-split-squat", 3, 10), new("cable-pull-through", 3, 12), new("cable-kickback", 3, 15), new("hip-abduction", 3, 15)]),
        new("focus-hips", BodyPart, "Inner and outer thighs", "Adductors and abductors",
            [new("sumo-squat", 3, 12), new("hip-abduction", 3, 15), new("hip-adduction", 3, 15), new("lateral-lunge", 3, 10), new("side-lying-leg-raise", 3, 15)]),
        new("focus-core", BodyPart, "Core", "No equipment except a bar to hang from",
            [new("plank", 3, 45), new("hanging-knee-raise", 3, 12), new("dead-bug", 3, 10), new("russian-twist", 3, 20), new("side-plank", 2, 30)]),
        new("five-by-five-a", Classic, "5x5 A", "Heavy basics; alternate with B",
            [new("back-squat", 5, 5), new("bench-press", 5, 5), new("barbell-row", 5, 5)]),
        new("five-by-five-b", Classic, "5x5 B", "Heavy basics; alternate with A",
            [new("back-squat", 5, 5), new("overhead-press", 5, 5), new("deadlift", 1, 5)]),
        new("german-volume-chest-back", Classic, "German Volume: chest and back", "Very high volume; use about 60% of your max. For experienced lifters",
            [new("decline-dumbbell-press", 10, 10), new("chin-up", 10, 10), new("incline-dumbbell-press", 3, 10), new("dumbbell-row", 3, 10)]),
        new("german-volume-legs", Classic, "German Volume: legs and abs", "Very high volume; use about 60% of your max. For experienced lifters",
            [new("back-squat", 10, 10), new("lying-leg-curl", 10, 10), new("cable-crunch", 3, 15)]),
        new("german-volume-arms-shoulders", Classic, "German Volume: arms and shoulders", "Very high volume; use about 60% of your max. For experienced lifters",
            [new("dip", 10, 10), new("hammer-curl", 10, 10), new("bent-over-lateral-raise", 3, 10), new("lateral-raise", 3, 10)]),
        new("murph", Classic, "Murph", "CrossFit hero workout for time: a mile run, 100 pull-ups, 200 push-ups, 300 squats, then run another mile",
            [new("running", 1, 10), new("pull-up", 10, 10), new("push-up", 10, 20), new("bodyweight-squat", 10, 30)]),
        new("arnold-golden-six", Famous, "Arnold: Golden Six", "Whole body, three days a week. Chin-ups and sit-ups to failure; overhead press replaces behind the neck",
            [new("back-squat", 4, 10), new("bench-press", 3, 10), new("chin-up", 3, 10), new("overhead-press", 4, 10), new("barbell-curl", 3, 10), new("sit-up", 3, 15)]),
        new("arnold-chest-back", Famous, "Arnold: chest and back", "From his Pump Club newsletter, done as supersets. A two-hour session, so start with fewer sets",
            [new("pull-up", 4, 10), new("incline-bench-press", 4, 10), new("bench-press", 4, 10), new("chin-up", 4, 15), new("dumbbell-fly", 4, 10), new("barbell-row", 4, 12), new("dumbbell-pullover", 4, 15), new("dip", 4, 10), new("cable-crossover", 4, 12), new("seated-cable-row", 4, 10), new("single-arm-cable-row", 4, 10)]),
        new("reg-park-5x5", Famous, "Reg Park: 5x5", "First phase of the original 5x5 by Arnold's idol. Three days a week; the first two sets of five are warm-ups",
            [new("back-extension", 3, 10), new("back-squat", 5, 5), new("bench-press", 5, 5), new("deadlift", 5, 5)]),
        new("rock-chest", Famous, "The Rock: chest", "Hercules training, as reported from Muscle & Fitness, 2014",
            [new("incline-bench-press", 4, 10), new("dumbbell-bench-press", 4, 12), new("incline-chest-press", 4, 12), new("dumbbell-fly", 3, 12), new("cable-crossover", 3, 15), new("dip", 3, 10)]),
        new("rock-back", Famous, "The Rock: back", "Hercules training, as reported from Muscle & Fitness, 2014",
            [new("pull-up", 4, 10), new("dumbbell-row", 4, 10), new("machine-row", 4, 10), new("close-grip-pulldown", 3, 12), new("seated-cable-row", 3, 12), new("straight-arm-pulldown", 3, 12), new("face-pull", 3, 12), new("dumbbell-shrug", 4, 12)]),
        new("rock-legs", Famous, "The Rock: legs", "Hercules training, as reported from Muscle & Fitness, 2014. Very high reps, so go light",
            [new("leg-extension", 4, 25), new("leg-press", 4, 50), new("walking-lunge", 4, 40), new("hack-squat", 4, 20), new("romanian-deadlift", 4, 12), new("lying-leg-curl", 4, 12), new("calf-raise", 5, 75), new("seated-calf-raise", 5, 50)]),
        new("rock-shoulders", Famous, "The Rock: shoulders", "Hercules training, as reported from Muscle & Fitness, 2014",
            [new("machine-shoulder-press", 4, 10), new("dumbbell-shoulder-press", 3, 10), new("lateral-raise", 4, 12), new("cable-lateral-raise", 3, 20), new("rear-delt-fly", 4, 12), new("bent-over-lateral-raise", 4, 10)]),
        new("rock-arms", Famous, "The Rock: arms", "Hercules training, as reported from Muscle & Fitness, 2014",
            [new("preacher-curl", 4, 12), new("ez-bar-curl", 4, 12), new("dumbbell-curl", 4, 12), new("rope-pushdown", 4, 12), new("cable-overhead-extension", 4, 12), new("dip", 4, 12)]),
        new("hemsworth-push", Famous, "Chris Hemsworth: push", "Avengers: Doomsday training, from his trainer Luke Zocchi. Rest 60 seconds between sets",
            [new("dumbbell-shoulder-press", 4, 10), new("incline-dumbbell-press", 3, 12), new("cable-lateral-raise", 4, 12), new("rear-delt-fly", 3, 15), new("triceps-pushdown", 3, 12)]),
        new("bruce-lee-1965", Famous, "Bruce Lee: 1965 gym card", "Arms and squats, from a copy of his Hong Kong gym card. Wrist curls to failure",
            [new("back-squat", 3, 10), new("overhead-triceps-extension", 4, 6), new("incline-dumbbell-curl", 4, 6), new("concentration-curl", 3, 10), new("barbell-curl", 3, 8), new("reverse-curl", 4, 6), new("wrist-curl", 4, 15)]),
    ];
}
