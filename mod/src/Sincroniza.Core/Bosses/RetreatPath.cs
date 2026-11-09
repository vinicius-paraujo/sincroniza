using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Bosses {
    /// <summary>
    /// One place a player passed while recording the way out of an arena. Positions are kept rather than keys,
    /// so a replay corrects itself at every point instead of adding up small differences; the abilities the
    /// player used are kept where they began, since some ways out need a dash or a double jump.
    /// </summary>
    public sealed class RetreatPoint {
        public float X { get; set; }
        public float Y { get; set; }

        /// <summary>The knight stood on the ground here, so a replay can begin from this point.</summary>
        public bool Grounded { get; set; }

        /// <summary>
        /// The horizontal direction the player held from here on: -1, 0 or 1. In the air the knight goes where the
        /// player holds, not towards a place, so a jump is replayed with the direction held rather than aimed at
        /// the points it passes. Null in recordings made before it was kept.
        /// </summary>
        public float? Input { get; set; }

        /// <summary>Where the knight faced, which sets the direction of a dash begun here.</summary>
        public bool FacingRight { get; set; }

        /// <summary>The recorded jump began here.</summary>
        public bool Jump { get; set; }

        /// <summary>
        /// For a jump, wall jump or double jump begun here, how long the player held the button, in seconds, which
        /// sets how high it goes. A replay that
        /// takes off a little later than the player did still jumps as high, where letting go at the place the
        /// player let go would cut it short. Null in recordings made before it was kept.
        /// </summary>
        public float? Hold { get; set; }

        /// <summary>The recorded jump was let go here, which sets its height.</summary>
        public bool Release { get; set; }

        public bool Dash { get; set; }

        /// <summary>
        /// The dash began from a wall the knight clung to. The game turns a knight round before dashing off a
        /// wall, so a replay must be on the wall when it dashes, or the dash goes the other way.
        /// </summary>
        public bool FromWall { get; set; }

        public bool DoubleJump { get; set; }
        public bool WallJump { get; set; }

        public bool Acts => Jump || Release || Dash || DoubleJump || WallJump;
    }

    /// <summary>What the knight is doing on one frame of a recording.</summary>
    public struct RetreatSample {
        public float X;
        public float Y;
        public bool Grounded;
        public bool FacingRight;
        public bool Jumping;
        public bool Dashing;
        public bool DoubleJumping;
        public bool WallJumping;
        public bool WallSliding;

        /// <summary>The horizontal direction held, -1, 0 or 1.</summary>
        public float Input;

        /// <summary>Seconds since the recording began.</summary>
        public float Time;

        /// <summary>
        /// The jump button is held. The game's jumping state ends on its own while the knight still rises for as
        /// long as the button stays down, so the button, not the state, says how high a jump went.
        /// </summary>
        public bool JumpHeld;
    }

    /// <summary>Chooses where a knight joins a recorded way out and when it has passed each point.</summary>
    public static class RetreatPath {
        /// <summary>
        /// How far above or below the knight a point may be and still count as on its floor. A point straight
        /// above on a platform can be nearer than one a few steps along the same floor, but only walking is
        /// available to reach the first point.
        /// </summary>
        public const float SameFloor = 1.5f;

        /// <summary>Close enough to a point to count as there, the spacing of the recording.</summary>
        public const float Reach = 0.5f;

        /// <summary>
        /// The nearest grounded point on the knight's floor; failing that, the nearest grounded point anywhere,
        /// so a knight off the recording is still taken somewhere; -1 for an empty path.
        /// </summary>
        /// <summary>
        /// The point on the ground nearest to the knight in any direction, where the Helper sets it down: it flies
        /// there through anything in the way, so the floor the knight stands on does not matter.
        /// </summary>
        /// <summary>
        /// The part of a recorded way that lies in the room being left. A way out that goes through a door keeps
        /// being recorded in the next room, whose points mean nothing here; walking or carrying a knight towards
        /// them leaves it stranded. The way ends at its last point before it first leaves the room's bounds.
        /// </summary>
        public static List<RetreatPoint> InRoom(IList<RetreatPoint> path, float width, float height) {
            var kept = new List<RetreatPoint>();
            foreach (var point in path) {
                if (point.X < 0f || point.X > width || point.Y < 0f || point.Y > height) break;
                kept.Add(point);
            }
            return kept;
        }

        public static int Closest(IList<RetreatPoint> path, float x, float y) {
            var best = Nearest(path, x, y, point => point.Grounded);
            return best >= 0 ? best : Nearest(path, x, y, point => true);
        }

        public static int Start(IList<RetreatPoint> path, float x, float y) {
            var best = Nearest(path, x, y, point => point.Grounded && Math.Abs(point.Y - y) <= SameFloor);
            return best >= 0 ? best : Nearest(path, x, y, point => point.Grounded);
        }

        /// <summary>
        /// True once the knight is at the point or already beyond it towards the next one. A dash or a fall
        /// carries the knight past several points in a frame, and it must not turn back for them.
        /// </summary>
        public static bool Passed(IList<RetreatPoint> path, int index, float x, float y) {
            var point = path[index];
            var dx = x - point.X;
            var dy = y - point.Y;
            if (dx * dx + dy * dy <= Reach * Reach) return true;
            if (index >= path.Count - 1) return false;
            var next = path[index + 1];
            return dx * (next.X - point.X) + dy * (next.Y - point.Y) > 0f;
        }

        /// <summary>Far enough to one side that a replay holds the direction without ever arriving.</summary>
        public const float Away = 10f;

        /// <summary>
        /// Where the replay steers the knight this frame. In the air it holds what the player held since the last
        /// point passed; on the ground, and for recordings without the direction held, it heads along the points.
        /// </summary>
        public static float Target(IList<RetreatPoint> path, int index, float x, bool grounded, float tolerance) {
            var held = index > 0 ? path[index - 1].Input : path[index].Input;
            if (!grounded && held is float direction) return direction == 0f ? x : x + Math.Sign(direction) * Away;
            return Heading(path, index, x, tolerance);
        }

        /// <summary>
        /// Where a knight on the ground rejoins the path when it already reached a later floor than the one the
        /// part in the air began from, such as a climb that took fewer wall jumps than the player's: the first point
        /// ahead on the knight's floor; -1 while it has not. A jump over a gap lands on the floor it left, so a knight
        /// standing there before the jump is never taken past it.
        /// </summary>
        public static int Landed(IList<RetreatPoint> path, int index, float y) {
            if (index <= 0 || index >= path.Count || path[index].Grounded) return -1;
            var from = index - 1;
            while (from >= 0 && !path[from].Grounded) from--;
            if (from < 0 || Math.Abs(path[from].Y - y) <= SameFloor) return -1;
            for (var i = index + 1; i < path.Count; i++) {
                if (path[i].Grounded && Math.Abs(path[i].Y - y) <= Reach) return i;
            }
            return -1;
        }

        /// <summary>
        /// How far along the path a replay looks for where to head. It is a distance, not a number of points, so
        /// a denser recording looks as far ahead as a sparse one.
        /// </summary>
        public const float LookAhead = 4f;

        /// <summary>
        /// Where a replay at this point heads: the first point ahead that lies to one side by more than the walk's
        /// tolerance. Along a jump the points climb more than they advance, and heading for one straight above
        /// stops the knight in the air for a moment though the player held the direction throughout. When nothing
        /// ahead lies to a side, the way out goes straight up or down here, and the last point looked at is kept.
        /// </summary>
        public static float Heading(IList<RetreatPoint> path, int index, float x, float tolerance) {
            var last = Ahead(path, index);
            // A point the knight already went beyond, such as one a jump was recorded at in the air above, would
            // turn it back to walk under the point again; only points the way the path came to this one are aimed
            // at. The way ahead can turn back, as off a wall, so it is the way in that counts.
            var way = index > 0
                ? Math.Sign(path[index].X - path[index - 1].X)
                : Math.Sign(path[Math.Min(index + 1, path.Count - 1)].X - path[index].X);
            for (var i = index; i <= last; i++) {
                var side = path[i].X - x;
                if (Math.Abs(side) <= tolerance) continue;
                if (way != 0 && Math.Sign(side) != way) continue;
                return path[i].X;
            }
            return path[last].X;
        }

        /// <summary>
        /// Whether a knight on the ground has reached where a jump took off. The jump is recorded on its first frame
        /// in the air, a little above the floor, so the place along the floor is what counts, not the height.
        /// </summary>
        public static bool TookOff(IList<RetreatPoint> path, int index, float x) {
            var point = path[index];
            // A jump straight up, such as one against a wall the knight cannot walk past, counts once beside it.
            var along = index + 1 < path.Count ? path[index + 1].X - point.X : 0f;
            if (Math.Abs(along) < 0.05f) return Math.Abs(x - point.X) <= Reach;
            return (x - point.X) * Math.Sign(along) >= 0f;
        }

        /// <summary>
        /// How far a knight in the air may stray from the recorded way before it is put back on it. Within it the
        /// game's own physics carry the knight, which looks natural and usually lands on the way again; beyond it
        /// a jump that falls short or a fall that drifts would end on spikes or under the platform aimed at.
        /// </summary>
        public const float Drift = 0.4f;

        /// <summary>
        /// The nearest place on the recorded way around the point being followed, from the one before it to the
        /// look-ahead, as x and y; null for an empty path. A replay that strays further than <see cref="Drift"/>
        /// from it is put back.
        /// </summary>
        public static (float X, float Y)? Nearest(IList<RetreatPoint> path, int index, float x, float y) {
            if (path == null || path.Count == 0) return null;
            index = Math.Max(0, Math.Min(index, path.Count - 1));
            var first = Math.Max(0, index - 1);
            var last = Ahead(path, index);
            (float X, float Y) best = (path[first].X, path[first].Y);
            var bestDistance = float.MaxValue;
            for (var i = first; i <= last; i++) {
                var a = path[i];
                var b = i < last ? path[i + 1] : a;
                var abx = b.X - a.X;
                var aby = b.Y - a.Y;
                var length = abx * abx + aby * aby;
                var t = length <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((x - a.X) * abx + (y - a.Y) * aby) / length));
                var px = a.X + abx * t;
                var py = a.Y + aby * t;
                var distance = (px - x) * (px - x) + (py - y) * (py - y);
                if (distance < bestDistance) {
                    bestDistance = distance;
                    best = (px, py);
                }
            }
            return best;
        }

        /// <summary>
        /// Where a knight in the air is put this frame: where it is while within <see cref="Drift"/> of the way, and
        /// otherwise the nearest place at that distance from it, so it is pulled only as far as needed.
        /// </summary>
        public static (float X, float Y) Kept(IList<RetreatPoint> path, int index, float x, float y) {
            var nearest = Nearest(path, index, x, y);
            if (nearest == null) return (x, y);
            var dx = x - nearest.Value.X;
            var dy = y - nearest.Value.Y;
            var distance = (float) Math.Sqrt(dx * dx + dy * dy);
            if (distance <= Drift) return (x, y);
            var scale = Drift / distance;
            return (nearest.Value.X + dx * scale, nearest.Value.Y + dy * scale);
        }

        private static int Ahead(IList<RetreatPoint> path, int index) {
            var last = Math.Min(index + 1, path.Count - 1);
            var travelled = 0f;
            while (last < path.Count - 1 && travelled < LookAhead) {
                var dx = path[last + 1].X - path[last].X;
                var dy = path[last + 1].Y - path[last].Y;
                travelled += (float) Math.Sqrt(dx * dx + dy * dy);
                last++;
            }
            return last;
        }

        private static int Nearest(IList<RetreatPoint> path, float x, float y, Func<RetreatPoint, bool> allowed) {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < path.Count; i++) {
                var point = path[i];
                if (!allowed(point)) continue;
                var distance = (point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y);
                if (distance < bestDistance) {
                    best = i;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Turns the knight's state, sampled every frame, into a recorded path: a point every <see cref="Spacing"/>
    /// units and, while the knight moves, at least every <see cref="Interval"/> seconds, plus every place where a
    /// jump begins or is let go and where an ability begins.
    /// </summary>
    public sealed class RetreatRecording {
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

        public void Sample(RetreatSample now) {
            var turned = Points.Count > 0 && now.Input != _last.Input;
            var point = new RetreatPoint {
                X = now.X, Y = now.Y, Grounded = now.Grounded, FacingRight = now.FacingRight, Input = now.Input,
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
            if (point.Jump || point.WallJump || point.DoubleJump) {
                _jump = point;
                _jumpedAt = now.Time;
            }
            else if (_jump != null && !now.JumpHeld) {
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
        public void Finish(float x, float y, bool grounded) {
            var last = Points.Count > 0 ? Points[Points.Count - 1] : null;
            if (last == null || last.X != x || last.Y != y) Points.Add(new RetreatPoint { X = x, Y = y, Grounded = grounded });
        }

        private bool Due(RetreatSample now) {
            var last = Points[Points.Count - 1];
            // Frame times are not exact multiples of the interval; a frame a hair early still counts.
            var dx = now.X - last.X;
            var dy = now.Y - last.Y;
            // A knight standing still still shifts by a hair from frame to frame; that is not movement.
            return now.Time - _keptAt >= Interval - 0.001f && dx * dx + dy * dy >= Still * Still;
        }

        private bool Far(float x, float y) {
            var last = Points[Points.Count - 1];
            return (last.X - x) * (last.X - x) + (last.Y - y) * (last.Y - y) >= Spacing * Spacing;
        }

        private static string Name(RetreatPoint point) =>
            point.Dash ? "dash" : point.DoubleJump ? "double jump" : point.WallJump ? "wall jump" : point.Jump ? "jump" : "jump released";
    }
}
