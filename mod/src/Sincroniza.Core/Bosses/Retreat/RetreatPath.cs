using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>Chooses where a knight joins a recorded way out and when it has passed each point.</summary>
    public static class RetreatPath
    {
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
        public static List<RetreatPoint> InRoom(IList<RetreatPoint> path, float width, float height)
        {
            var kept = new List<RetreatPoint>();
            foreach (var point in path)
            {
                if (point.X < 0f || point.X > width || point.Y < 0f || point.Y > height) break;
                kept.Add(point);
            }
            return kept;
        }

        public static int Closest(IList<RetreatPoint> path, float x, float y)
        {
            var best = Nearest(path, x, y, point => point.Grounded);
            return best >= 0 ? best : Nearest(path, x, y, point => true);
        }

        public static int Start(IList<RetreatPoint> path, float x, float y)
        {
            var best = Nearest(path, x, y, point => point.Grounded && Math.Abs(point.Y - y) <= SameFloor);
            return best >= 0 ? best : Nearest(path, x, y, point => point.Grounded);
        }

        /// <summary>
        /// True once the knight is at the point or already beyond it towards the next one. A dash or a fall
        /// carries the knight past several points in a frame, and it must not turn back for them.
        /// </summary>
        public static bool Passed(IList<RetreatPoint> path, int index, float x, float y)
        {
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
        public static float Target(IList<RetreatPoint> path, int index, float x, bool grounded, float tolerance)
        {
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
        public static int Landed(IList<RetreatPoint> path, int index, float y)
        {
            if (index <= 0 || index >= path.Count || path[index].Grounded) return -1;
            var from = index - 1;
            while (from >= 0 && !path[from].Grounded) from--;
            if (from < 0 || Math.Abs(path[from].Y - y) <= SameFloor) return -1;
            for (var i = index + 1; i < path.Count; i++)
            {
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
        public static float Heading(IList<RetreatPoint> path, int index, float x, float tolerance)
        {
            var last = Ahead(path, index);
            // A point the knight already went beyond, such as one a jump was recorded at in the air above, would
            // turn it back to walk under the point again; only points the way the path came to this one are aimed
            // at. The way ahead can turn back, as off a wall, so it is the way in that counts.
            var way = index > 0
                ? Math.Sign(path[index].X - path[index - 1].X)
                : Math.Sign(path[Math.Min(index + 1, path.Count - 1)].X - path[index].X);
            for (var i = index; i <= last; i++)
            {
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
        public static bool TookOff(IList<RetreatPoint> path, int index, float x)
        {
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
        public static (float X, float Y)? Nearest(IList<RetreatPoint> path, int index, float x, float y)
        {
            if (path == null || path.Count == 0) return null;
            index = Math.Max(0, Math.Min(index, path.Count - 1));
            var first = Math.Max(0, index - 1);
            var last = Ahead(path, index);
            (float X, float Y) best = (path[first].X, path[first].Y);
            var bestDistance = float.MaxValue;
            for (var i = first; i <= last; i++)
            {
                var a = path[i];
                var b = i < last ? path[i + 1] : a;
                var abx = b.X - a.X;
                var aby = b.Y - a.Y;
                var length = abx * abx + aby * aby;
                var t = length <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((x - a.X) * abx + (y - a.Y) * aby) / length));
                var px = a.X + abx * t;
                var py = a.Y + aby * t;
                var distance = (px - x) * (px - x) + (py - y) * (py - y);
                if (distance < bestDistance)
                {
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
        public static (float X, float Y) Kept(IList<RetreatPoint> path, int index, float x, float y)
        {
            var nearest = Nearest(path, index, x, y);
            if (nearest == null) return (x, y);
            var dx = x - nearest.Value.X;
            var dy = y - nearest.Value.Y;
            var distance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (distance <= Drift) return (x, y);
            var scale = Drift / distance;
            return (nearest.Value.X + dx * scale, nearest.Value.Y + dy * scale);
        }

        private static int Ahead(IList<RetreatPoint> path, int index)
        {
            var last = Math.Min(index + 1, path.Count - 1);
            var travelled = 0f;
            while (last < path.Count - 1 && travelled < LookAhead)
            {
                var dx = path[last + 1].X - path[last].X;
                var dy = path[last + 1].Y - path[last].Y;
                travelled += (float)Math.Sqrt(dx * dx + dy * dy);
                last++;
            }
            return last;
        }

        private static int Nearest(IList<RetreatPoint> path, float x, float y, Func<RetreatPoint, bool> allowed)
        {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < path.Count; i++)
            {
                var point = path[i];
                if (!allowed(point)) continue;
                var distance = (point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y);
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }
}
