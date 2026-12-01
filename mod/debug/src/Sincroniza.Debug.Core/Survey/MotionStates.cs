using System;
using System.Collections.Generic;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>One frame of a body as it is shown, for enemies driven by components rather than machines.</summary>
public struct BodyFrame
{
    public int Id;
    public double Time;
    public float X, Y;
    public float RotationZ;
    public float ScaleX;

    /// <summary>Whether the body is drawn; null for a body without a renderer.</summary>
    public bool? Drawn;
}

/// <summary>
/// Names what a body visibly does, so enemies without a state machine can be required to keep moving the way a
/// machine's states are required: a climber turning a corner, a crawler turning back, a centipede burrowing.
/// </summary>
/// <remarks>
/// The states are read from the shown body, so every copy names the same motion whether it runs the original or
/// shows the replica.
/// </remarks>
public sealed class MotionStates
{
    public const string Machine = "Body";

    /// <summary>Distance over <see cref="MoveWindow"/> above which a body counts as moving.</summary>
    private const float MoveDistance = 1f;
    private const double MoveWindow = 1.0;

    /// <summary>A corner is named once the body is this close to a quarter turn, so a turn in progress is not.</summary>
    private const float QuarterTolerance = 10f;

    private readonly Dictionary<int, Last> _last = new Dictionary<int, Last>();

    private sealed class Last
    {
        public int ScaleSign;
        public bool? Drawn;
        public double AnchorTime;
        public float AnchorX, AnchorY;
    }

    /// <summary>The motion states this frame shows.</summary>
    public IEnumerable<string> Observe(BodyFrame frame)
    {
        var states = new List<string>();
        string quarter = Quarter(frame.RotationZ);
        if (quarter != null) states.Add(State("Rot" + quarter));

        int sign = Math.Sign(frame.ScaleX);
        if (!_last.TryGetValue(frame.Id, out Last last))
        {
            _last[frame.Id] = new Last { ScaleSign = sign, Drawn = frame.Drawn, AnchorTime = frame.Time, AnchorX = frame.X, AnchorY = frame.Y };
            return states;
        }

        if (sign != 0 && last.ScaleSign != 0 && sign != last.ScaleSign) states.Add(State("Turn"));
        if (sign != 0) last.ScaleSign = sign;

        if (frame.Drawn.HasValue && last.Drawn.HasValue && frame.Drawn != last.Drawn) states.Add(State(frame.Drawn.Value ? "Shown" : "Hidden"));
        last.Drawn = frame.Drawn;

        if (frame.Time - last.AnchorTime >= MoveWindow)
        {
            float dx = frame.X - last.AnchorX, dy = frame.Y - last.AnchorY;
            if (Math.Sqrt(dx * dx + dy * dy) >= MoveDistance) states.Add(State("Moving"));
            last.AnchorTime = frame.Time;
            last.AnchorX = frame.X;
            last.AnchorY = frame.Y;
        }

        return states;
    }

    private static string State(string name) => Machine + "=" + name;

    private static string Quarter(float rotation)
    {
        float angle = ((rotation % 360f) + 360f) % 360f;
        int nearest = (int)Math.Round(angle / 90f) * 90 % 360;
        float off = Math.Abs(angle - nearest);
        return Math.Min(off, 360f - off) <= QuarterTolerance ? nearest.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
    }
}
