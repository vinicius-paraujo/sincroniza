using System;

namespace Sincroniza.Core.Helper
{
    /// <summary>What the Helper is doing at a moment of one carry.</summary>
    public enum HelperPhase
    {
        /// <summary>Flying down to the knight.</summary>
        Appear,
        /// <summary>Taking hold of the knight where it stands.</summary>
        Hold,
        /// <summary>Flying the knight to where it is let go, through anything in the way.</summary>
        Carry,
        /// <summary>Letting go of the knight.</summary>
        Release,
        /// <summary>Hovering where it let go, while the knight walks the rest of the way on its own.</summary>
        Hover,
    }

    /// <summary>Where the Helper and the knight are at a moment of a carry.</summary>
    public struct HelperPose
    {
        public HelperPhase Phase;
        public float HelperX, HelperY;

        /// <summary>True while the knight hangs from the Helper and goes where it goes.</summary>
        public bool Holding;
        public float KnightX, KnightY;
    }

    /// <summary>
    /// One carry of the knight by the Helper, from where the knight is to where it is let go. Everything is a
    /// function of the time since the carry began, so every player's game draws the same flight from the same
    /// two points and duration, without positions being sent each frame.
    /// </summary>
    public sealed class HelperFlight
    {
        /// <summary>The shortest and longest carry, from appearing to letting go; nearer points take less.</summary>
        public const float ShortestSeconds = 1.5f, LongestSeconds = 2f;

        /// <summary>A carry this long or longer takes the longest time.</summary>
        public const float FarDistance = 20f;

        /// <summary>How high above the knight the Helper flies while holding it.</summary>
        public const float HoldHeight = 2.2f;

        /// <summary>How far above the knight the Helper comes from.</summary>
        public const float ArrivalHeight = 9f;

        // Parts of the whole carry: arriving and taking hold are quick and fixed; the flight takes the rest.
        private const float AppearShare = 0.22f, HoldShare = 0.1f, ReleaseShare = 0.08f;

        /// <param name="startX">Where the Helper is when the carry begins: above the knight when it comes from out of
        /// sight, or where it hovered when it comes back for a knight that got stuck.</param>
        public HelperFlight(float fromX, float fromY, float toX, float toY, float? startX = null, float? startY = null)
        {
            StartX = startX ?? fromX;
            StartY = startY ?? fromY + ArrivalHeight;
            FromX = fromX;
            FromY = fromY;
            ToX = toX;
            ToY = toY;
            Duration = DurationFor(Distance(fromX, fromY, toX, toY));
        }

        public float StartX { get; }
        public float StartY { get; }
        public float FromX { get; }
        public float FromY { get; }
        public float ToX { get; }
        public float ToY { get; }

        /// <summary>Seconds from appearing to letting go.</summary>
        public float Duration { get; }

        /// <summary>The carry's length grows with the distance, from the shortest to the longest time.</summary>
        public static float DurationFor(float distance)
        {
            var share = Math.Max(0f, Math.Min(1f, distance / FarDistance));
            return ShortestSeconds + (LongestSeconds - ShortestSeconds) * share;
        }

        public static float Distance(float ax, float ay, float bx, float by) =>
            (float)Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        /// <summary>True once the knight has been let go.</summary>
        public bool Released(float time) => time >= Duration;

        public HelperPose At(float time)
        {
            var appear = Duration * AppearShare;
            var hold = Duration * HoldShare;
            var release = Duration * ReleaseShare;
            var carry = Duration - appear - hold - release;
            if (time < appear)
            {
                // Towards the knight, slowing as it nears it.
                var t = Ease(time / appear);
                return new HelperPose
                {
                    Phase = HelperPhase.Appear,
                    HelperX = StartX + (FromX - StartX) * t,
                    HelperY = StartY + (FromY + HoldHeight - StartY) * t,
                    KnightX = FromX,
                    KnightY = FromY,
                };
            }
            if (time < appear + hold)
            {
                return new HelperPose { Phase = HelperPhase.Hold, Holding = true, HelperX = FromX, HelperY = FromY + HoldHeight, KnightX = FromX, KnightY = FromY };
            }
            if (time < appear + hold + carry)
            {
                var t = Ease((time - appear - hold) / carry);
                var x = FromX + (ToX - FromX) * t;
                // An arc over the straight line, so the flight reads as flying and not sliding.
                var lift = (float)Math.Sin(t * Math.PI) * Math.Min(3f, Distance(FromX, FromY, ToX, ToY) * 0.2f);
                var y = FromY + (ToY - FromY) * t + lift;
                return new HelperPose { Phase = HelperPhase.Carry, Holding = true, HelperX = x, HelperY = y + HoldHeight, KnightX = x, KnightY = y };
            }
            if (time < Duration)
            {
                return new HelperPose { Phase = HelperPhase.Release, HelperX = ToX, HelperY = ToY + HoldHeight, KnightX = ToX, KnightY = ToY };
            }
            return new HelperPose { Phase = HelperPhase.Hover, HelperX = ToX, HelperY = ToY + HoldHeight, KnightX = ToX, KnightY = ToY };
        }

        /// <summary>Seconds the Helper takes to fly away once it is no longer needed.</summary>
        public const float DepartSeconds = 0.6f;

        /// <summary>The Helper flying up and out of sight from where it was; null once it is gone.</summary>
        public static HelperPose? Departing(float x, float y, float time)
        {
            if (time >= DepartSeconds) return null;
            var t = Ease(time / DepartSeconds);
            return new HelperPose { Phase = HelperPhase.Hover, HelperX = x + 2f * t, HelperY = y + ArrivalHeight * t };
        }

        private static float Ease(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }
    }
}
