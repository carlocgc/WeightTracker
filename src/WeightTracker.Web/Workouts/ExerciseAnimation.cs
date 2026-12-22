using System.Globalization;
using System.Net;
using System.Text;

namespace WeightTracker.Web.Workouts;

public enum Joint
{
    Hand,
    Shoulder,
    Hip,
    Knee,
    Ankle,
    Toe
}

public enum Load
{
    None,
    Barbell,
    Dumbbell,
    Cable,

    /// <summary>A cable from the side to each hand, seen from the front.</summary>
    SideCables,
    Kettlebell,
    Pad,
    Wheel
}

/// <summary>
/// Limb directions in degrees, each pointing away from the hip or shoulder: 0 is right, 90 is down, -90 is up.
/// The figure faces right. Far limbs are drawn only when they are given. From the front they are the left limbs, given as
/// if they were right ones, and copy the right limbs when left out.
/// </summary>
public sealed record Pose(double Torso, double UpperArm, double Forearm, double Thigh, double Shin, double Foot = 0)
{
    public double? FarUpperArm { get; init; }

    public double? FarForearm { get; init; }

    public double? FarThigh { get; init; }

    public double? FarShin { get; init; }

    /// <summary>How far the shoulders are shrugged.</summary>
    public double Lift { get; init; }

    /// <summary>Shorter when the body leans towards the viewer.</summary>
    public double TorsoLength { get; init; } = 34;

    /// <summary>Shorter when the forearm points towards the viewer.</summary>
    public double ForearmLength { get; init; } = 16;

    /// <summary>Draws a hand pointing this way, for wrist exercises.</summary>
    public double? Wrist { get; init; }
}

/// <param name="Anchor">The joint that stays still, at (<paramref name="X"/>, <paramref name="Y"/>).</param>
public sealed record Motion(Pose Start, Pose End, Joint Anchor, double X, double Y)
{
    public Load Load { get; init; }

    public Joint LoadAt { get; init; } = Joint.Hand;

    /// <summary>SVG path data for fixed equipment.</summary>
    public string Props { get; init; } = string.Empty;

    /// <summary>Where the cable is attached.</summary>
    public (double X, double Y) Pulley { get; init; }

    /// <summary>Draws the figure from the front, with both sides mirrored.</summary>
    public bool Front { get; init; }

    /// <summary>Leaves out the floor line, for a figure seen from above or in water.</summary>
    public bool NoFloor { get; init; }

    /// <summary>From the front, only the right side holds a load.</summary>
    public bool OneSided { get; init; }

    /// <summary>How far the anchor has moved by the end, as in a jump.</summary>
    public (double X, double Y) Shift { get; init; }

    /// <summary>Moves the hand in a straight line and works out the elbow, as when pressing a bar.</summary>
    public bool StraightPath { get; init; }
}

/// <summary>Turns two poses into a looping SVG. Interpolating angles rather than points keeps limb lengths constant.</summary>
public static class ExerciseAnimation
{
    private const int Steps = 8;
    private const double Width = 140;
    private const double UpperArmLength = 17;
    private const double LegLength = 22;
    private const double FootLength = 9;
    private const double HandLength = 7;
    private const double HeadDistance = 12;
    private const double ShoulderHalfWidth = 11;
    private const double HipHalfWidth = 6;

    // Drawing order, back to front.
    private static readonly (string Name, string CssClass)[] Layers =
    [
        ("farLeg", "limb limb--far"),
        ("farArm", "limb limb--far"),
        ("leg", "limb"),
        ("body", "limb"),
        ("load", "load"),
        ("arm", "limb limb--arm"),
    ];

    public static string Render(Motion motion, string title)
    {
        var frames = Enumerable.Range(0, Steps + 1)
            .Select(step => BuildFrame(motion, (1 - Math.Cos(Math.PI * step / Steps)) / 2))
            .ToList();
        frames = [.. frames, .. frames.AsEnumerable().Reverse().Skip(1)];

        var svg = new StringBuilder("<svg class=\"exercise-animation\" viewBox=\"0 0 140 140\" role=\"img\" aria-label=\"")
            .Append(WebUtility.HtmlEncode(title))
            .Append(" demonstration\"><path class=\"prop\" d=\"").Append(motion.NoFloor ? null : "M4 131H136 ").Append(motion.Props).Append("\"/>");

        foreach (var (name, cssClass) in Layers.Where(layer => frames[0].Paths.ContainsKey(layer.Name)))
        {
            svg.Append("<path class=\"").Append(cssClass).Append("\">");
            AppendAnimate(svg, "d", frames.Select(frame => frame.Paths[name]));
            svg.Append("</path>");
        }

        svg.Append("<circle class=\"head\" r=\"6.5\">");
        AppendAnimate(svg, "cx", frames.Select(frame => Number(frame.Head.X)));
        AppendAnimate(svg, "cy", frames.Select(frame => Number(frame.Head.Y)));
        return svg.Append("</circle></svg>").ToString();
    }

    private static Frame BuildFrame(Motion motion, double t)
    {
        double Mix(Func<Pose, double> angle) => angle(motion.Start) + (angle(motion.End) - angle(motion.Start)) * t;

        // Positions are relative to the hip until Place moves the anchor to its fixed spot.
        var hip = new Point(0, 0);
        var torso = Mix(pose => pose.Torso);
        var shoulder = hip.Move(torso, Mix(pose => pose.TorsoLength));
        var head = shoulder.Move(torso, HeadDistance);
        var neck = shoulder.Move(torso, Mix(pose => pose.Lift));
        var armRoot = motion.Front ? neck.Move(torso + 90, ShoulderHalfWidth) : neck;
        var legRoot = motion.Front ? hip with { X = hip.X + HipHalfWidth } : hip;

        var forearmLength = Mix(pose => pose.ForearmLength);
        var elbow = armRoot.Move(Mix(pose => pose.UpperArm), UpperArmLength);
        var hand = elbow.Move(Mix(pose => pose.Forearm), forearmLength);
        if (motion.StraightPath)
        {
            (elbow, hand) = SolveStraightPath(motion, armRoot, t);
        }

        var grip = motion.Start.Wrist.HasValue ? hand.Move(Mix(pose => pose.Wrist ?? 0), HandLength) : hand;

        var knee = legRoot.Move(Mix(pose => pose.Thigh), LegLength);
        var ankle = knee.Move(Mix(pose => pose.Shin), LegLength);
        var toe = ankle.Move(Mix(pose => pose.Foot), FootLength);

        Point At(Joint joint) => joint switch
        {
            Joint.Hand => grip,
            Joint.Shoulder => shoulder,
            Joint.Hip => hip,
            Joint.Knee => knee,
            Joint.Ankle => ankle,
            _ => toe
        };

        var anchor = At(motion.Anchor);
        Point Place(Point point) =>
            new(point.X - anchor.X + motion.X + motion.Shift.X * t, point.Y - anchor.Y + motion.Y + motion.Shift.Y * t);
        string Line(params Point[] points) =>
            "M" + string.Join("L", points.Select(Place).Select(point => $"{Number(point.X)} {Number(point.Y)}"));

        var paths = new Dictionary<string, string> { ["body"] = Line(hip, shoulder) };
        var load = Place(At(motion.LoadAt));
        if (motion.Front)
        {
            // The left side mirrors the right one unless it has its own angles.
            var leftArmRoot = neck.Move(torso - 90, ShoulderHalfWidth);
            var leftElbow = new Point(leftArmRoot.X + armRoot.X - elbow.X, leftArmRoot.Y + elbow.Y - armRoot.Y);
            var leftHand = new Point(leftArmRoot.X + armRoot.X - hand.X, leftArmRoot.Y + hand.Y - armRoot.Y);
            if (motion.Start.FarUpperArm.HasValue)
            {
                leftElbow = leftArmRoot.Move(180 - Mix(pose => pose.FarUpperArm ?? pose.UpperArm), UpperArmLength);
                leftHand = leftElbow.Move(180 - Mix(pose => pose.FarForearm ?? pose.Forearm), forearmLength);
            }

            var leftLegRoot = hip with { X = hip.X - HipHalfWidth };
            var leftKnee = leftLegRoot.Move(180 - Mix(pose => pose.FarThigh ?? pose.Thigh), LegLength);
            var leftAnkle = leftKnee.Move(180 - Mix(pose => pose.FarShin ?? pose.Shin), LegLength);

            paths["leg"] = Line(ankle, knee, legRoot, leftLegRoot, leftKnee, leftAnkle);
            paths["arm"] = Line(hand, elbow, armRoot, leftArmRoot, leftElbow, leftHand);
            if (motion.Load != Load.None)
            {
                var left = motion.LoadAt switch
                {
                    Joint.Hand => leftHand,
                    Joint.Knee => leftKnee,
                    _ => leftAnkle
                };
                paths["load"] = FrontLoad(motion, motion.OneSided ? null : Place(left), load);
            }

            return new Frame(paths, Place(head));
        }

        paths["leg"] = Line(hip, knee, ankle, toe);
        paths["arm"] = motion.Start.Wrist.HasValue ? Line(armRoot, elbow, hand, grip) : Line(armRoot, elbow, hand);
        if (motion.Start.FarThigh.HasValue)
        {
            var farKnee = hip.Move(Mix(pose => pose.FarThigh ?? pose.Thigh), LegLength);
            var farAnkle = farKnee.Move(Mix(pose => pose.FarShin ?? pose.Shin), LegLength);
            paths["farLeg"] = Line(hip, farKnee, farAnkle, farAnkle.Move(50, FootLength / 2));
        }

        if (motion.Start.FarUpperArm.HasValue)
        {
            var farElbow = armRoot.Move(Mix(pose => pose.FarUpperArm ?? pose.UpperArm), UpperArmLength);
            paths["farArm"] = Line(armRoot, farElbow, farElbow.Move(Mix(pose => pose.FarForearm ?? pose.Forearm), forearmLength));
        }

        if (motion.Load != Load.None)
        {
            paths["load"] = SideLoad(motion, load);
        }

        return new Frame(paths, Place(head));
    }

    private static (Point Elbow, Point Hand) SolveStraightPath(Motion motion, Point shoulder, double t)
    {
        static Point Reach(Pose pose) =>
            new Point(0, 0).Move(pose.UpperArm, UpperArmLength).Move(pose.Forearm, pose.ForearmLength);

        var start = Reach(motion.Start);
        var end = Reach(motion.End);
        var target = new Point(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);
        var forearmLength = motion.Start.ForearmLength;
        var distance = Math.Clamp(Math.Sqrt(target.X * target.X + target.Y * target.Y), 2, UpperArmLength + forearmLength);
        var direction = Math.Atan2(target.Y, target.X) * 180 / Math.PI;

        // Law of cosines gives the elbow bend; the poses decide which way the elbow points.
        var cosine = (UpperArmLength * UpperArmLength + distance * distance - forearmLength * forearmLength)
            / (2 * UpperArmLength * distance);
        var bend = Math.Acos(Math.Clamp(cosine, -1, 1)) * 180 / Math.PI;
        var side = Math.Sign(motion.Start.UpperArm - motion.Start.Forearm + motion.End.UpperArm - motion.End.Forearm);

        return (shoulder.Move(direction + side * bend, UpperArmLength), shoulder.Move(direction, distance));
    }

    private static string SideLoad(Motion motion, Point at) => motion.Load switch
    {
        Load.Barbell => Circle(at, 10) + Circle(at, 1),
        Load.Dumbbell => Dumbbell(at),
        Load.Cable => $"M{Number(motion.Pulley.X)} {Number(motion.Pulley.Y)}L{Number(at.X)} {Number(at.Y)}" + Circle(at, 2),
        Load.Pad => Circle(at, 5),
        Load.Kettlebell => Kettlebell(at),
        _ => Circle(at, 7)
    };

    private static string FrontLoad(Motion motion, Point? leftHand, Point right)
    {
        var left = leftHand ?? right;
        string Each(Func<Point, string> draw) => (leftHand.HasValue ? draw(left) : null) + draw(right);

        return motion.Load switch
        {
            Load.Barbell => $"M{Number(left.X - 22)} {Number(right.Y)}H{Number(right.X + 22)}"
                + $"M{Number(left.X - 18)} {Number(right.Y - 9)}v18M{Number(right.X + 18)} {Number(right.Y - 9)}v18",
            Load.Cable => $"M{Number(motion.Pulley.X)} {Number(motion.Pulley.Y)}V{Number(right.Y)}"
                + $"M{Number(left.X - 6)} {Number(right.Y)}H{Number(right.X + 6)}",
            Load.SideCables => SideCable(motion.Pulley.X, motion.Pulley.Y, right)
                + (leftHand.HasValue ? SideCable(Width - motion.Pulley.X, motion.Pulley.Y, left) : null),
            Load.Pad => Each(point => Circle(point, 4)),
            Load.Wheel => Each(point => Circle(point, 7)),
            Load.Kettlebell => Each(Kettlebell),
            _ => Each(Dumbbell)
        };
    }

    private static string SideCable(double x, double y, Point to) =>
        $"M{Number(x)} {Number(y)}L{Number(to.X)} {Number(to.Y)}" + Circle(to, 2);

    private static string Kettlebell(Point hand) =>
        $"M{Number(hand.X)} {Number(hand.Y)}v3" + Circle(hand with { Y = hand.Y + 8 }, 5);

    private static string Circle(Point center, double radius)
    {
        var (r, d) = (Number(radius), Number(radius * 2));
        return $"M{Number(center.X - radius)} {Number(center.Y)}a{r} {r} 0 1 0 {d} 0a{r} {r} 0 1 0 -{d} 0";
    }

    private static string Dumbbell(Point center)
    {
        var (left, right, top) = (Number(center.X - 7), Number(center.X + 7), Number(center.Y - 4));
        return $"M{left} {Number(center.Y)}h14M{left} {top}v8M{right} {top}v8";
    }

    private static void AppendAnimate(StringBuilder svg, string attribute, IEnumerable<string> values) =>
        svg.Append("<animate attributeName=\"").Append(attribute)
            .Append("\" dur=\"3s\" repeatCount=\"indefinite\" values=\"").AppendJoin(';', values).Append("\"/>");

    private static string Number(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

    private sealed record Frame(Dictionary<string, string> Paths, Point Head);

    private readonly record struct Point(double X, double Y)
    {
        public Point Move(double degrees, double length) =>
            new(X + Math.Cos(degrees * Math.PI / 180) * length, Y + Math.Sin(degrees * Math.PI / 180) * length);
    }
}
