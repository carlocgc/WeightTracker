namespace WeightTracker.Web.Workouts;

/// <param name="Slug">Stored in routines and workouts. Never change or remove one that has been released.</param>
/// <param name="IsBodyweight">The recorded weight is added weight, so zero is normal.</param>
/// <param name="HasDistance">For cardio machines that report a distance.</param>
public sealed record Exercise(
    string Slug,
    string Name,
    string Muscle,
    string Equipment,
    string[] Cues,
    Motion Motion,
    bool IsBodyweight = false,
    bool HasDistance = false)
{
    public const string CardioGroup = "Cardio";

    /// <summary>Logged as minutes, distance and calories rather than weight and reps.</summary>
    public bool IsCardio => Muscle == CardioGroup;
}

public static class ExerciseCatalog
{
    private const string Seat = "M36 101H62 M40 101L35 60 M49 101V131";
    private const string FlatBench = "M22 107H84 M30 107V131 M76 107V131";

    private static readonly Pose Standing = new(-90, 90, 90, 90, 90);
    private static readonly Pose Lying = new(180, -90, -90, 10, 90);
    private static readonly Pose Seated = new(-96, 110, 40, 0, 90);
    private static readonly Pose SeatedFront = new(-90, 85, 85, 55, 90);

    public static IReadOnlyList<Exercise> All { get; } =
    [
        new("back-squat", "Back squat", "Legs", "Barbell",
            ["Rest the bar on your upper back, not your neck.", "Sit down between your hips with your knees over your toes.", "Drive up through your whole foot."],
            new(Standing with { UpperArm = 125, Forearm = -70 }, new(-62, 145, -50, 12, 112), Joint.Ankle, 62, 126) { Load = Load.Barbell, LoadAt = Joint.Shoulder }),
        new("front-squat", "Front squat", "Legs", "Barbell",
            ["Rest the bar on the front of your shoulders.", "Keep your elbows high all the way down.", "Stay upright as you stand."],
            new(Standing with { UpperArm = 5, Forearm = -170 }, new(-74, 5, -170, 14, 116), Joint.Ankle, 62, 126) { Load = Load.Barbell }),
        new("goblet-squat", "Goblet squat", "Legs", "Dumbbell",
            ["Hold the dumbbell against your chest.", "Sit down with your elbows inside your knees.", "Keep your chest up as you stand."],
            new(Standing with { UpperArm = 75, Forearm = -60 }, new(-68, 80, -50, 12, 114), Joint.Ankle, 62, 126) { Load = Load.Dumbbell }),
        new("romanian-deadlift", "Romanian deadlift", "Legs", "Barbell",
            ["Push your hips back with a slight knee bend.", "Slide the bar down your thighs with a flat back.", "Stop when your hamstrings are tight, then drive your hips forward."],
            new(Standing, new(-12, 108, 106, 68, 93), Joint.Ankle, 62, 126) { Load = Load.Barbell }),
        new("leg-press", "Leg press", "Legs", "Machine",
            ["Keep your lower back on the pad.", "Lower until your knees are well bent.", "Press without locking your knees hard."],
            new(new(-140, 80, 50, -88, 22, -120), new(-140, 80, 50, -50, -16, -120), Joint.Hip, 46, 112) { Load = Load.Pad, LoadAt = Joint.Ankle, Props = "M52 119L14 86 M44 119V131" }),
        new("lunge", "Dumbbell lunge", "Legs", "Dumbbell",
            ["Take a long step and keep your chest up.", "Lower your back knee towards the floor.", "Push up through your front foot."],
            new(Standing with { Thigh = 62, Shin = 78, FarThigh = 118, FarShin = 122 }, Standing with { Thigh = 15, Shin = 95, FarThigh = 88, FarShin = 160 }, Joint.Ankle, 85, 126) { Load = Load.Dumbbell }),
        new("bulgarian-split-squat", "Bulgarian split squat", "Legs", "Dumbbell",
            ["Rest your back foot on a bench.", "Lower straight down over your front foot.", "Drive up through your front heel."],
            new(Standing with { Thigh = 85, Shin = 92, FarThigh = 109, FarShin = 172 }, new(-80, 90, 90, 20, 105) { FarThigh = 83, FarShin = 216 }, Joint.Ankle, 80, 126) { Load = Load.Dumbbell, Props = "M30 112H60 M35 112V131 M55 112V131" }),
        new("leg-extension", "Leg extension", "Legs", "Machine",
            ["Line your knees up with the pivot.", "Straighten your legs fully.", "Lower slowly."],
            new(Seated with { Shin = 100 }, Seated with { Shin = 8, Foot = -60 }, Joint.Hip, 50, 95) { Load = Load.Pad, LoadAt = Joint.Ankle, Props = Seat }),
        new("leg-curl", "Seated leg curl", "Legs", "Machine",
            ["Sit back against the pad.", "Pull your heels down and under you.", "Let the weight up slowly."],
            new(Seated with { Shin = 5, Foot = -70 }, Seated with { Shin = 115, Foot = 20 }, Joint.Hip, 50, 95) { Load = Load.Pad, LoadAt = Joint.Ankle, Props = Seat }),
        new("hip-thrust", "Hip thrust", "Legs", "Barbell",
            ["Rest your shoulder blades on the bench.", "Drive your hips up until your body is level.", "Squeeze your glutes and keep your chin tucked."],
            new(new(-145, 45, 25, -45, 55), new(-180, 25, -5, 0, 90), Joint.Shoulder, 38, 104) { Load = Load.Barbell, LoadAt = Joint.Hip, Props = "M20 111H46 M24 111V131 M42 111V131" }),
        new("calf-raise", "Standing calf raise", "Legs", "Dumbbell",
            ["Stand with the balls of your feet on a step.", "Lower your heels below the step.", "Rise as high as you can and pause."],
            new(Standing with { Foot = -15 }, Standing with { Foot = 55 }, Joint.Toe, 72, 120) { Load = Load.Dumbbell, Props = "M68 131V124H92V131" }),

        new("deadlift", "Deadlift", "Back", "Barbell",
            ["Start with the bar over the middle of your feet.", "Brace, keep your back flat and push the floor away.", "Keep the bar close and stand tall."],
            new(new(-35, 100, 100, 25, 108), Standing, Joint.Ankle, 62, 126) { Load = Load.Barbell }),
        new("barbell-row", "Barbell row", "Back", "Barbell",
            ["Hinge forward with a flat back.", "Pull the bar to your lower ribs.", "Lower it without standing up."],
            new(new(-22, 97, 97, 62, 98), new(-22, 190, 85, 62, 98), Joint.Ankle, 55, 126) { Load = Load.Barbell }),
        new("dumbbell-row", "One-arm dumbbell row", "Back", "Dumbbell",
            ["Support yourself with one hand on a bench.", "Pull the dumbbell towards your hip.", "Lower it until your arm is straight."],
            new(new(-14, 95, 95, 66, 98) { FarUpperArm = 55, FarForearm = 85 }, new(-14, 190, 88, 66, 98) { FarUpperArm = 55, FarForearm = 85 }, Joint.Ankle, 42, 126) { Load = Load.Dumbbell, Props = "M78 112H126 M84 112V131 M120 112V131" }),
        new("pull-up", "Pull-up", "Back", "Bodyweight",
            ["Hang with straight arms, hands just wider than your shoulders.", "Pull your elbows down until your chin passes the bar.", "Lower all the way with control."],
            new(new(-90, -70, -75, 90, 92), new(-90, 50, -95, 90, 92), Joint.Hand, 91, 20) { Front = true, StraightPath = true, Props = "M30 20H110 M34 20V6 M106 20V6" }, IsBodyweight: true),
        new("lat-pulldown", "Lat pulldown", "Back", "Cable",
            ["Sit tall with your thighs under the pad.", "Pull the bar to your upper chest.", "Let it up until your arms are straight."],
            new(SeatedFront with { UpperArm = -65, Forearm = -78 }, SeatedFront with { UpperArm = 58, Forearm = -100 }, Joint.Hip, 70, 88) { Front = true, StraightPath = true, Load = Load.Cable, Pulley = (70, 4), Props = "M52 94H88 M70 94V131" }),
        new("seated-cable-row", "Seated cable row", "Back", "Cable",
            ["Sit tall with a slight knee bend.", "Pull the handle to your stomach.", "Reach forward without rounding your back."],
            new(new(-78, 25, 12, -20, 20, -80), new(-95, 150, 5, -20, 20, -80), Joint.Hip, 42, 108) { Load = Load.Cable, StraightPath = true, Pulley = (132, 90), Props = "M26 115H60 M42 115V131 M92 92V131" }),

        new("bench-press", "Bench press", "Chest", "Barbell",
            ["Set your feet and pull your shoulder blades together.", "Lower the bar to your mid chest.", "Press up until your arms are straight."],
            new(Lying, Lying with { UpperArm = 20, Forearm = -110 }, Joint.Hip, 78, 100) { Load = Load.Barbell, StraightPath = true, Props = FlatBench }),
        new("incline-bench-press", "Incline bench press", "Chest", "Barbell",
            ["Set the bench to about 30 degrees.", "Lower the bar to your upper chest.", "Press straight up."],
            new(Lying with { Torso = -148, Thigh = 0 }, Lying with { Torso = -148, Thigh = 0, UpperArm = 30, Forearm = -105 }, Joint.Hip, 76, 103) { Load = Load.Barbell, StraightPath = true, Props = "M34 85L72 110H90 M50 96V131 M82 110V131" }),
        new("dumbbell-bench-press", "Dumbbell bench press", "Chest", "Dumbbell",
            ["Start with the dumbbells level with your chest.", "Press up and slightly together.", "Lower until your elbows are just below the bench."],
            new(Lying, Lying with { UpperArm = 25, Forearm = -100 }, Joint.Hip, 78, 100) { Load = Load.Dumbbell, StraightPath = true, Props = FlatBench }),
        new("chest-press", "Machine chest press", "Chest", "Machine",
            ["Set the handles level with your mid chest.", "Press forward without shrugging.", "Return until you feel a stretch."],
            new(Seated with { UpperArm = 145, Forearm = 5 }, Seated with { UpperArm = 12, Forearm = 2 }, Joint.Hip, 50, 95) { Load = Load.Pad, StraightPath = true, Props = Seat }),
        new("push-up", "Push-up", "Chest", "Bodyweight",
            ["Keep a straight line from head to heels.", "Lower your chest close to the floor.", "Push up without letting your hips sag."],
            new(new(-21, 90, 90, 159, 159, 90), new(-5.2, 180, 46, 174.8, 174.8, 90), Joint.Ankle, 22, 120), IsBodyweight: true),
        new("dip", "Dip", "Chest", "Bodyweight",
            ["Start with straight arms and lean slightly forward.", "Lower until your upper arms are level.", "Press up without swinging."],
            new(new(-86, 90, 90, 95, 150, 70), new(-68, 185, 75, 95, 150, 70), Joint.Hand, 72, 78) { StraightPath = true, Props = "M48 82H98 M52 82V131 M94 82V131" }, IsBodyweight: true),

        new("overhead-press", "Overhead press", "Shoulders", "Barbell",
            ["Start with the bar at your collarbones.", "Brace, then press straight up.", "Finish with the bar over the middle of your feet."],
            new(Standing with { UpperArm = 60, Forearm = -95 }, Standing with { UpperArm = -72, Forearm = -84 }, Joint.Ankle, 76, 126) { Front = true, StraightPath = true, Load = Load.Barbell }),
        new("dumbbell-shoulder-press", "Dumbbell shoulder press", "Shoulders", "Dumbbell",
            ["Sit tall with the dumbbells at ear height.", "Press up without arching your back.", "Lower with control."],
            new(SeatedFront with { UpperArm = 40, Forearm = -90 }, SeatedFront with { UpperArm = -75, Forearm = -88 }, Joint.Hip, 70, 88) { Front = true, StraightPath = true, Load = Load.Dumbbell, Props = "M52 94H88 M70 94V131" }),
        new("lateral-raise", "Lateral raise", "Shoulders", "Dumbbell",
            ["Keep a slight bend in your elbows.", "Raise your arms out to shoulder height.", "Lower slowly without swinging."],
            new(Standing with { UpperArm = 82, Forearm = 78 }, Standing with { UpperArm = 2, Forearm = 8 }, Joint.Ankle, 76, 126) { Front = true, Load = Load.Dumbbell }),

        new("barbell-curl", "Barbell curl", "Arms", "Barbell",
            ["Keep your elbows by your sides.", "Curl the bar up without leaning back.", "Lower until your arms are straight."],
            new(Standing with { Forearm = 86 }, Standing with { UpperArm = 84, Forearm = -55 }, Joint.Ankle, 62, 126) { Load = Load.Barbell }),
        new("dumbbell-curl", "Dumbbell curl", "Arms", "Dumbbell",
            ["Turn your palms up as you curl.", "Keep your upper arms still.", "Lower slowly."],
            new(Standing with { Forearm = 86 }, Standing with { UpperArm = 84, Forearm = -58 }, Joint.Ankle, 62, 126) { Load = Load.Dumbbell }),
        new("hammer-curl", "Hammer curl", "Arms", "Dumbbell",
            ["Keep your palms facing each other.", "Curl without swinging your elbows forward.", "Lower slowly."],
            new(Standing with { Forearm = 86 }, Standing with { UpperArm = 88, Forearm = -45 }, Joint.Ankle, 62, 126) { Load = Load.Dumbbell }),
        new("triceps-pushdown", "Triceps pushdown", "Arms", "Cable",
            ["Pin your elbows to your sides.", "Push down until your arms are straight.", "Let the handle up to chest height."],
            new(Standing with { UpperArm = 95, Forearm = -25 }, Standing with { UpperArm = 95, Forearm = 80 }, Joint.Ankle, 56, 126) { Load = Load.Cable, Pulley = (88, 6), Props = "M88 6H112V131" }),
        new("overhead-triceps-extension", "Overhead triceps extension", "Arms", "Dumbbell",
            ["Hold the dumbbell overhead with both hands.", "Lower it behind your head, elbows pointing up.", "Straighten your arms without flaring your elbows."],
            new(Standing with { UpperArm = -98, Forearm = 125 }, Standing with { UpperArm = -92, Forearm = 268 }, Joint.Ankle, 66, 126) { Load = Load.Dumbbell }),
        new("skull-crusher", "Skull crusher", "Arms", "Barbell",
            ["Start with the bar over your shoulders.", "Bend only your elbows to lower it towards your forehead.", "Straighten your arms."],
            new(Lying with { UpperArm = -98 }, Lying with { UpperArm = -98, Forearm = -200 }, Joint.Hip, 82, 100) { Load = Load.Barbell, Props = FlatBench }),

        new("crunch", "Crunch", "Core", "Bodyweight",
            ["Lie with your knees bent.", "Curl your shoulders off the floor.", "Lower slowly without pulling your neck."],
            new(new(180, 215, 100, -55, 60), new(212, 247, 132, -55, 60), Joint.Hip, 74, 122), IsBodyweight: true),
        new("hanging-leg-raise", "Hanging leg raise", "Core", "Bodyweight",
            ["Hang with straight arms.", "Raise your legs without swinging.", "Lower them slowly."],
            new(new(-90, -90, -90, 90, 94, 60), new(-90, -90, -90, -5, 15, -30), Joint.Hand, 60, 14) { Props = "M40 14H80 M44 14V4 M76 14V4" }, IsBodyweight: true),
        new("ab-wheel", "Ab wheel rollout", "Core", "Bodyweight",
            ["Kneel with the wheel under your shoulders.", "Roll forward with your stomach tight.", "Pull back before your lower back sags."],
            new(new(-20, 65, 65, 80, 180, 180), new(-2, 27, 27, 132, 180, 180), Joint.Knee, 40, 126) { Load = Load.Wheel }, IsBodyweight: true),

        new("treadmill", "Treadmill", Exercise.CardioGroup, "Machine",
            ["Stand tall and look ahead, not at your feet.", "Take short, quick steps that land under your hips.", "Let go of the rails once you are steady."],
            new(
                new(-84, 135, 45, 60, 95) { FarUpperArm = 60, FarForearm = -25, FarThigh = 115, FarShin = 155 },
                new(-84, 60, -25, 115, 155, 60) { FarUpperArm = 135, FarForearm = 45, FarThigh = 60, FarShin = 95 },
                Joint.Hip, 62, 79) { Props = "M20 131V126H112V131 M106 126L114 66H100" },
            HasDistance: true),
        new("assault-bike", "Assault bike", Exercise.CardioGroup, "Machine",
            ["Set the seat so your knee stays slightly bent at the bottom.", "Push and pull the handles in time with your legs.", "Start easier than you think: it gets harder the faster you go."],
            new(
                new(-70, 40, 5, 0, 106) { FarUpperArm = 100, FarForearm = -20, FarThigh = 51, FarShin = 85 },
                new(-70, 100, -20, 51, 85) { FarUpperArm = 40, FarForearm = 5, FarThigh = 0, FarShin = 106 },
                Joint.Hip, 56, 72)
            {
                Load = Load.Cable, Pulley = (90, 98),
                Props = "M46 77H66 M56 77L72 102H106 M72 102L52 131 M106 124V131 M86 104a20 20 0 1 0 40 0a20 20 0 1 0 -40 0",
            },
            HasDistance: true),
        new("stair-master", "Stair master", Exercise.CardioGroup, "Machine",
            ["Stand upright with your hands resting lightly on the rails.", "Put your whole foot on each step.", "Push through your heel rather than leaning on your arms."],
            new(
                new(-78, 72, 11, -2, 95) { FarThigh = 76, FarShin = 110 },
                new(-78, 72, 11, 76, 110) { FarThigh = -2, FarShin = 95 },
                Joint.Hip, 60, 74) { Props = "M44 131V121H70V101H98V131 M98 101V60H84" }),
        new("rowing-machine", "Rowing machine", Exercise.CardioGroup, "Machine",
            ["Push with your legs first, then lean back, then pull.", "Bring the handle to your lower ribs.", "Go back in the opposite order: arms, body, legs."],
            new(new(-65, 25, 20, -66, 40, -60), new(-108, 130, -5, -20, 4, -60), Joint.Ankle, 102, 106)
            {
                Load = Load.Cable, Pulley = (122, 96),
                Props = "M22 120H122 M30 120V131 M122 122V131 M108 108a14 14 0 1 0 28 0a14 14 0 1 0 -28 0",
            },
            HasDistance: true),
        new("elliptical", "Elliptical", Exercise.CardioGroup, "Machine",
            ["Stand tall with your weight over your heels.", "Push and pull the handles as you stride.", "Keep your feet flat on the pedals."],
            new(
                new(-86, 110, -5, 47, 88) { FarUpperArm = 45, FarForearm = 5, FarThigh = 94, FarShin = 125 },
                new(-86, 45, 5, 94, 125) { FarUpperArm = 110, FarForearm = -5, FarThigh = 47, FarShin = 88 },
                Joint.Hip, 58, 74)
            {
                Load = Load.Cable, Pulley = (92, 104),
                Props = "M26 131V125H104 M88 109a16 16 0 1 0 32 0a16 16 0 1 0 -32 0",
            },
            HasDistance: true),
        new("ski-machine", "Ski machine", Exercise.CardioGroup, "Machine",
            ["Start tall with your arms up and slightly bent.", "Drive the handles down by bending at your hips and knees.", "Finish with your hands by your thighs, then stand tall again."],
            new(new(-84, -28, -50, 88, 92), new(-58, 68, 82, 58, 106), Joint.Ankle, 54, 126)
            {
                Load = Load.Cable, Pulley = (112, 16), Props = "M112 131V10H98",
            },
            HasDistance: true),
    ];

    private static readonly Dictionary<string, Exercise> BySlug = All.ToDictionary(exercise => exercise.Slug);

    public static Exercise? Find(string? slug) =>
        slug is not null && BySlug.TryGetValue(slug, out var exercise) ? exercise : null;
}
