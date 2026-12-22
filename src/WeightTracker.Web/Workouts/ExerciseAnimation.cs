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
    Pad,
    Wheel
}

/// <summary>
/// Limb directions in degrees, each pointing away from the hip or shoulder: 0 is right, 90 is down, -90 is up.
/// The figure faces right. Far limbs are drawn only when they are given.
/// </summary>
public sealed record Pose(double Torso, double UpperArm, double Forearm, double Thigh, double Shin, double Foot = 0)
{
    public double? FarUpperArm { get; init; }

    public double? FarForearm { get; init; }

    public double? FarThigh { get; init; }

    public double? FarShin { get; init; }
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

    /// <summary>Leaves out the floor line, for a figure lying on a bench seen from above.</summary>
    public bool FromAbove { get; init; }

    /// <summary>Moves the hand in a straight line and works out the elbow, as when pressing a bar.</summary>
    public bool StraightPath { get; init; }
}

/// <summary>Turns two poses into a looping SVG. Interpolating angles rather than points keeps limb lengths constant.</summary>
public static class ExerciseAnimation
{
    private const int Steps = 8;
    private const double TorsoLength = 34;
    private const double UpperArmLength = 17;
    private const double ForearmLength = 16;
    private const double LegLength = 22;
    private const double FootLength = 9;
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
            .Append(" demonstration\"><path class=\"prop\" d=\"").Append(motion.FromAbove ? null : "M4 131H136 ").Append(motion.Props).Append("\"/>");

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
        var shoulder = hip.Move(Mix(pose => pose.Torso), TorsoLength);
        var head = hip.Move(Mix(pose => pose.Torso), TorsoLength + HeadDistance);
        var armRoot = motion.Front ? shoulder with { X = shoulder.X + ShoulderHalfWidth } : shoulder;
        var legRoot = motion.Front ? hip with { X = hip.X + HipHalfWidth } : hip;

        var elbow = armRoot.Move(Mix(pose => pose.UpperArm), UpperArmLength);
        var hand = elbow.Move(Mix(pose => pose.Forearm), ForearmLength);
        if (motion.StraightPath)
        {
            (elbow, hand) = SolveStraightPath(motion, armRoot, t);
        }

        var knee = legRoot.Move(Mix(pose => pose.Thigh), LegLength);
        var ankle = knee.Move(Mix(pose => pose.Shin), LegLength);
        var toe = ankle.Move(Mix(pose => pose.Foot), FootLength);

        Point At(Joint joint) => joint switch
        {
            Joint.Hand => hand,
            Joint.Shoulder => shoulder,
            Joint.Hip => hip,
            Joint.Knee => knee,
            Joint.Ankle => ankle,
            _ => toe
        };

        var anchor = At(motion.Anchor);
        Point Place(Point point) => new(point.X - anchor.X + motion.X, point.Y - anchor.Y + motion.Y);
        Point Mirror(Point point) => point with { X = -point.X };
        string Line(params Point[] points) =>
            "M" + string.Join("L", points.Select(Place).Select(point => $"{Number(point.X)} {Number(point.Y)}"));

        var paths = new Dictionary<string, string> { ["body"] = Line(hip, shoulder) };
        if (motion.Front)
        {
            paths["leg"] = Line(ankle, knee, legRoot, Mirror(legRoot), Mirror(knee), Mirror(ankle));
            paths["arm"] = Line(hand, elbow, armRoot, Mirror(armRoot), Mirror(elbow), Mirror(hand));
        }
        else
        {
            paths["leg"] = Line(hip, knee, ankle, toe);
            paths["arm"] = Line(shoulder, elbow, hand);
        }

        if (motion.Start.FarThigh.HasValue)
        {
            var farKnee = hip.Move(Mix(pose => pose.FarThigh ?? pose.Thigh), LegLength);
            var farAnkle = farKnee.Move(Mix(pose => pose.FarShin ?? pose.Shin), LegLength);
            paths["farLeg"] = Line(hip, farKnee, farAnkle, farAnkle.Move(50, FootLength / 2));
        }

        if (motion.Start.FarUpperArm.HasValue)
        {
            var farElbow = shoulder.Move(Mix(pose => pose.FarUpperArm ?? pose.UpperArm), UpperArmLength);
            paths["farArm"] = Line(shoulder, farElbow, farElbow.Move(Mix(pose => pose.FarForearm ?? pose.Forearm), ForearmLength));
        }

        if (motion.Load != Load.None)
        {
            var at = At(motion.LoadAt);
            paths["load"] = motion.Front ? FrontLoad(motion, Place(Mirror(at)), Place(at)) : SideLoad(motion, Place(at));
        }

        return new Frame(paths, Place(head));
    }

    private static (Point Elbow, Point Hand) SolveStraightPath(Motion motion, Point shoulder, double t)
    {
        static Point Reach(Pose pose) =>
            new Point(0, 0).Move(pose.UpperArm, UpperArmLength).Move(pose.Forearm, ForearmLength);

        var start = Reach(motion.Start);
        var end = Reach(motion.End);
        var target = new Point(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);
        var distance = Math.Clamp(Math.Sqrt(target.X * target.X + target.Y * target.Y), 2, UpperArmLength + ForearmLength);
        var direction = Math.Atan2(target.Y, target.X) * 180 / Math.PI;

        // Law of cosines gives the elbow bend; the poses decide which way the elbow points.
        var cosine = (UpperArmLength * UpperArmLength + distance * distance - ForearmLength * ForearmLength)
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
        _ => Circle(at, 7)
    };

    private static string FrontLoad(Motion motion, Point left, Point right) => motion.Load switch
    {
        Load.Barbell => $"M{Number(left.X - 22)} {Number(right.Y)}H{Number(right.X + 22)}"
            + $"M{Number(left.X - 18)} {Number(right.Y - 9)}v18M{Number(right.X + 18)} {Number(right.Y - 9)}v18",
        Load.Cable => $"M{Number(motion.Pulley.X)} {Number(motion.Pulley.Y)}V{Number(right.Y)}"
            + $"M{Number(left.X - 6)} {Number(right.Y)}H{Number(right.X + 6)}",
        Load.Pad => Circle(left, 4) + Circle(right, 4),
        _ => Dumbbell(left) + Dumbbell(right)
    };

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
