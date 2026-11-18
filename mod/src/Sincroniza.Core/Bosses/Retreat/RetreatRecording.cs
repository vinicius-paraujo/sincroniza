using System.Collections.Generic;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>
    /// Turns the knight's state, sampled every frame, into a recorded path: a point every <see cref="Spacing"/>
    /// units and, while the knight moves, at least every <see cref="Interval"/> seconds, plus every place where a
    /// jump begins or is let go and where an ability begins.
    /// </summary>
    public sealed class RetreatRecording
    {
        public const float Spacing = 0.2f;

        /// <summary>
        /// The longest gap between two points while the knight moves. The top of a jump and a slow fall cover
        /// little ground, and the direction the player held there is what a replay copies in the air.
        /// </summary>
        public const float Interval = 1f / 30f;

        private float _keptAt;

        /// <summary>Less than this between frames counts as standing still.</summary>
        public const float Still = 0.05f;

        private RetreatSample _last;
        private RetreatPoint _jump;
        private float _jumpedAt;

        public List<RetreatPoint> Points { get; } = new List<RetreatPoint>();

        /// <summary>The ability last kept, for the recorder to show; empty before any.</summary>
        public string LastAction { get; private set; } = "";

        public void Sample(RetreatSample now)
        {
            var turned = Points.Count > 0 && now.Input != _last.Input;
            var point = new RetreatPoint
            {
                X = now.X,
                Y = now.Y,
                Grounded = now.Grounded,
                FacingRight = now.FacingRight,
                Input = now.Input,
                Jump = now.Jumping && !_last.Jumping,
                Release = !now.Jumping && _last.Jumping,
                Dash = now.Dashing && !_last.Dashing,
                // The dash ends the slide on the frame it begins, so the wall is known from the frame before.
                FromWall = now.Dashing && !_last.Dashing && _last.WallSliding,
                DoubleJump = now.DoubleJumping && !_last.DoubleJumping,
                // The game's wall jump only starts the jumping state, so a jump begun while clinging is the wall jump.
                WallJump = (now.WallJumping && !_last.WallJumping) || (now.Jumping && !_last.Jumping && _last.WallSliding),
            };
            _last = now;
            if (point.Jump || point.WallJump || point.DoubleJump)
            {
                _jump = point;
                _jumpedAt = now.Time;
            }
            else if (_jump != null && !now.JumpHeld)
            {
                _jump.Hold = now.Time - _jumpedAt;
                _jump = null;
            }
            // A change of direction is kept where it happened, since the replay holds each one until the next point.
            if (!point.Acts && !turned && Points.Count > 0 && !Far(now.X, now.Y) && !Due(now)) return;
            Points.Add(point);
            _keptAt = now.Time;
            if (point.Acts) LastAction = Name(point);
        }

        /// <summary>Keeps the place where the recording stops, which is where a replay ends.</summary>
        public void Finish(float x, float y, bool grounded)
        {
            var last = Points.Count > 0 ? Points[Points.Count - 1] : null;
            if (last == null || last.X != x || last.Y != y) Points.Add(new RetreatPoint { X = x, Y = y, Grounded = grounded });
        }

        private bool Due(RetreatSample now)
        {
            var last = Points[Points.Count - 1];
            // Frame times are not exact multiples of the interval; a frame a hair early still counts.
            var dx = now.X - last.X;
            var dy = now.Y - last.Y;
            // A knight standing still still shifts by a hair from frame to frame; that is not movement.
            return now.Time - _keptAt >= Interval - 0.001f && dx * dx + dy * dy >= Still * Still;
        }

        private bool Far(float x, float y)
        {
            var last = Points[Points.Count - 1];
            return (last.X - x) * (last.X - x) + (last.Y - y) * (last.Y - y) >= Spacing * Spacing;
        }

        private static string Name(RetreatPoint point) =>
            point.Dash ? "dash" : point.DoubleJump ? "double jump" : point.WallJump ? "wall jump" : point.Jump ? "jump" : "jump released";
    }
}
