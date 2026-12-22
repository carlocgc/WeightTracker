namespace WeightTracker.Web.Workouts;

/// <summary>Which muscles each strength exercise trains. Finer than <see cref="Exercise.Muscle"/>, which only groups the library.</summary>
public static class MuscleMap
{
    /// <summary>What a set counts for a muscle that helps rather than leads.</summary>
    public const decimal HelpingShare = 0.5m;

    /// <summary>From head to toe.</summary>
    public static IReadOnlyList<string> Muscles { get; } =
    [
        "Traps", "Front delts", "Side delts", "Rear delts", "Upper chest", "Chest", "Upper back", "Lats", "Biceps", "Triceps", "Forearms",
        "Abs", "Obliques", "Lower back", "Glutes", "Abductors", "Adductors", "Quads", "Hamstrings", "Calves", "Shins",
    ];

    // Main muscles, helping muscles, then the exercises that train them.
    private static readonly (string Main, string Helping, string Slugs)[] Groups =
    [
        ("Quads, Glutes", "Adductors, Lower back", "back-squat front-squat box-squat overhead-squat"),
        ("Quads, Glutes", "Adductors", "goblet-squat leg-press lunge bulgarian-split-squat hack-squat bodyweight-squat smith-squat pistol-squat single-leg-box-squat jump-squat box-jump step-up barbell-lunge reverse-lunge walking-lunge split-squat smith-split-squat single-leg-press"),
        ("Quads, Glutes, Adductors", "", "sumo-squat sumo-barbell-squat lateral-lunge"),
        ("Quads, Glutes", "Abductors, Adductors", "curtsy-lunge"),
        ("Quads, Glutes", "Calves", "sled-push"),
        ("Quads", "", "leg-extension wall-sit single-leg-extension sissy-squat"),
        ("Hamstrings, Glutes", "Lower back", "romanian-deadlift dumbbell-romanian-deadlift single-leg-romanian-deadlift stiff-leg-deadlift good-morning glute-ham-raise kettlebell-swing"),
        ("Hamstrings", "Calves", "leg-curl lying-leg-curl single-leg-curl standing-leg-curl nordic-curl"),
        ("Hamstrings", "Glutes", "leg-ball-curl"),
        ("Glutes", "Hamstrings", "hip-thrust glute-bridge barbell-glute-bridge single-leg-glute-bridge single-leg-hip-thrust cable-kickback glute-kickback cable-pull-through"),
        ("Glutes", "Hamstrings, Lower back", "reverse-hyper"),
        ("Abductors", "Glutes", "hip-abduction cable-hip-abduction side-lying-leg-raise band-side-step"),
        ("Adductors", "", "hip-adduction cable-hip-adduction side-lying-adduction"),
        ("Adductors", "Obliques", "copenhagen-plank"),
        ("Calves", "", "calf-raise seated-calf-raise machine-calf-raise single-leg-calf-raise leg-press-calf-raise"),
        ("Shins", "", "tibialis-raise"),

        ("Glutes, Hamstrings, Lower back", "Quads, Traps, Upper back, Forearms", "deadlift deficit-deadlift rack-pull"),
        ("Glutes, Quads, Adductors", "Hamstrings, Lower back, Traps, Forearms", "sumo-deadlift"),
        ("Glutes, Quads", "Hamstrings, Lower back, Traps, Forearms", "trap-bar-deadlift"),
        ("Lats, Upper back", "Biceps, Rear delts, Lower back", "barbell-row dumbbell-bent-over-row t-bar-row"),
        ("Lats, Upper back", "Biceps, Rear delts", "dumbbell-row seated-cable-row chest-supported-row seal-row inverted-row single-arm-cable-row machine-row"),
        ("Lats, Upper back", "Biceps, Abs, Obliques", "renegade-row"),
        ("Lats", "Biceps, Upper back, Forearms", "pull-up neutral-grip-pull-up"),
        ("Lats, Biceps", "Upper back, Forearms", "chin-up"),
        ("Lats", "Biceps, Upper back", "lat-pulldown close-grip-pulldown single-arm-pulldown"),
        ("Lats", "", "straight-arm-pulldown"),
        ("Lats", "Chest, Triceps", "dumbbell-pullover"),
        ("Forearms", "Lats", "dead-hang"),
        ("Traps", "Lats, Upper back", "scapular-pull-up"),
        ("Lower back", "Glutes, Hamstrings", "back-extension superman"),
        ("Traps, Side delts", "Biceps", "upright-row cable-upright-row"),
        ("Traps", "Forearms", "barbell-shrug dumbbell-shrug"),

        ("Chest", "Front delts, Triceps", "bench-press dumbbell-bench-press chest-press decline-bench-press decline-dumbbell-press smith-bench-press single-arm-dumbbell-press push-up incline-push-up knee-push-up"),
        ("Chest, Triceps", "Front delts", "dip floor-press"),
        ("Chest", "Front delts", "dumbbell-fly machine-fly cable-crossover"),
        ("Upper chest", "Chest, Front delts, Triceps", "incline-bench-press incline-dumbbell-press incline-chest-press decline-push-up"),
        ("Upper chest", "Chest, Front delts", "incline-dumbbell-fly low-cable-fly"),

        ("Front delts", "Side delts, Triceps, Upper chest", "overhead-press dumbbell-shoulder-press standing-dumbbell-press seated-barbell-press machine-shoulder-press arnold-press single-arm-shoulder-press push-press pike-push-up"),
        ("Front delts, Upper chest", "Triceps", "landmine-press"),
        ("Front delts", "", "front-raise"),
        ("Side delts", "", "lateral-raise cable-lateral-raise machine-lateral-raise"),
        ("Rear delts", "Upper back", "rear-delt-fly bent-over-lateral-raise"),
        ("Rear delts, Upper back", "Traps", "face-pull"),
        ("Rear delts", "", "external-rotation"),

        ("Biceps", "Forearms", "barbell-curl dumbbell-curl preacher-curl cable-curl ez-bar-curl incline-dumbbell-curl concentration-curl spider-curl single-arm-cable-curl high-cable-curl machine-curl"),
        ("Biceps, Forearms", "", "hammer-curl rope-hammer-curl"),
        ("Forearms", "Biceps", "reverse-curl"),
        ("Triceps", "", "triceps-pushdown overhead-triceps-extension skull-crusher rope-pushdown single-arm-pushdown cable-overhead-extension triceps-kickback dumbbell-skull-crusher"),
        ("Triceps", "Chest, Front delts", "close-grip-bench-press bench-dip machine-dip diamond-push-up"),
        ("Forearms", "", "wrist-curl reverse-wrist-curl plate-pinch"),

        ("Abs", "Obliques", "plank crunch hanging-leg-raise ab-wheel cable-crunch hollow-hold l-sit sit-up reverse-crunch lying-leg-raise v-up dead-bug hanging-knee-raise toes-to-bar machine-crunch"),
        ("Abs, Obliques", "", "bicycle-crunch mountain-climber"),
        ("Obliques", "Abs", "side-plank russian-twist cable-woodchop pallof-press side-bend"),
        ("Lower back", "Abs, Glutes", "bird-dog"),

        ("Forearms, Traps", "Abs, Obliques", "farmers-carry"),
        ("Forearms, Obliques", "Traps", "suitcase-carry"),
        ("Front delts", "Traps, Abs, Obliques", "overhead-carry"),
        ("Glutes, Hamstrings, Traps", "Quads, Lower back", "power-clean"),
        ("Glutes, Front delts", "Hamstrings, Quads, Traps, Triceps", "clean-and-press"),
        ("Glutes, Hamstrings, Traps", "Quads, Front delts, Lower back", "snatch dumbbell-snatch"),
        ("Quads, Glutes, Front delts", "Triceps", "thruster wall-ball"),
        ("Chest, Quads", "Front delts, Triceps, Abs", "burpee"),
        ("Calves", "Side delts, Abductors", "jumping-jack"),
    ];

    private static readonly Dictionary<string, (string Muscle, decimal Share)[]> BySlug = Groups
        .SelectMany(group => group.Slugs.Split(' ').Select(slug => (
            Slug: slug,
            Muscles: Split(group.Main, 1).Concat(Split(group.Helping, HelpingShare)).ToArray())))
        .ToDictionary(item => item.Slug, item => item.Muscles);

    /// <summary>The muscles a set counts towards, and how much. Empty for cardio.</summary>
    public static IReadOnlyList<(string Muscle, decimal Share)> For(string slug) => BySlug.GetValueOrDefault(slug, []);

    private static IEnumerable<(string, decimal)> Split(string muscles, decimal share) =>
        muscles.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(muscle => (muscle, share));
}
