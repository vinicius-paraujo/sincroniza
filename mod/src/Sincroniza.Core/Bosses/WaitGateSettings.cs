using Sincroniza.Core.Bosses.Retreat;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses
{
    /// <summary>Where a knight that gives up waiting is walked back to: the room's entrance, short of the fight.</summary>
    public sealed class WaitGateSettings
    {
        /// <summary>
        /// The way out recorded by a player, from deep in the arena to a place where the fight is not started.
        /// A knight that gives up joins it at the nearest point and follows it to the end.
        /// </summary>
        public List<RetreatPoint> Path { get; set; } = new List<RetreatPoint>();

        /// <summary>
        /// For an arena reached from both sides, the way out for a knight that came in from the left. Empty when
        /// the arena has a single way out.
        /// </summary>
        public List<RetreatPoint> LeftPath { get; set; } = new List<RetreatPoint>();

        /// <summary>The way out for a knight that came in from the right; see <see cref="LeftPath"/>.</summary>
        public List<RetreatPoint> RightPath { get; set; } = new List<RetreatPoint>();

        /// <summary>The way out recorded for one side, or the single one; never null.</summary>
        public List<RetreatPoint> PathOf(RetreatSide side)
        {
            var path = side == RetreatSide.Left ? LeftPath : side == RetreatSide.Right ? RightPath : Path;
            return path ?? new List<RetreatPoint>();
        }

        public void SetPath(RetreatSide side, List<RetreatPoint> path)
        {
            if (side == RetreatSide.Left) LeftPath = path;
            else if (side == RetreatSide.Right) RightPath = path;
            else Path = path;
        }

        /// <summary>
        /// The arena is reached through one entrance that splits into two ways, so the left and right ways out are
        /// picked by the half of the room the knight gives up in, not by the door it came through.
        /// </summary>
        public bool Fork { get; set; }

        /// <summary>True when the arena keeps a way out for each side.</summary>
        public bool TwoSided => PathOf(RetreatSide.Left).Count > 0 || PathOf(RetreatSide.Right).Count > 0;

        /// <summary>
        /// The way out for a knight that entered the room from this side: the one recorded for that side, then the
        /// single one, then the other side's, so a knight is always walked out along something recorded when
        /// anything is. Null when nothing is recorded and the knight is walked straight at <see cref="Exit"/>.
        /// </summary>
        public List<RetreatPoint> PathFor(RetreatSide entered)
        {
            var other = entered == RetreatSide.Left ? RetreatSide.Right : RetreatSide.Left;
            foreach (var side in new[] { entered, RetreatSide.Single, other })
            {
                var path = PathOf(side);
                if (path.Count > 0) return path;
            }
            return null;
        }

        /// <summary>
        /// Without a recorded path, the transition point the knight walks straight towards, such as "right1".
        /// It knows nothing of the ground, so it only suits rooms whose entrance is on the arena's floor.
        /// </summary>
        public string Exit { get; set; }

        /// <summary>
        /// The door the arena editor brings the knight in through, so every arena can be reached from the editor
        /// alone; empty when the knight is walked there by hand.
        /// </summary>
        public string Door { get; set; } = "";

        /// <summary>Progress flags the arena editor clears before travelling, so the room is as a player first meets it.</summary>
        public List<string> FalseFields { get; set; } = new List<string>();

        /// <summary>How far inside the room from that entrance the knight stops, so it leaves through no door.</summary>
        public float Margin { get; set; } = 3f;

        /// <summary>
        /// The battle gates that enclose the arena, by object name. A room can hold gates of other encounters,
        /// such as on the way in, and those must neither be drawn nor widen the waiting area.
        /// </summary>
        public List<string> Gates { get; set; } = new List<string>();

        /// <summary>
        /// How high above the gates' base the waiting area reaches. Negative means no limit: any point above the
        /// floor between the gates counts, which suits arenas with nothing overhead to stand on.
        /// </summary>
        public float Height { get; set; } = -1f;

        /// <summary>
        /// How far below the gates' base the waiting area reaches. Gates stand on steps or ledges in some arenas,
        /// with the floor the knights fight on lower down.
        /// </summary>
        public float Below { get; set; } = WaitArea.Floor;

        /// <summary>
        /// How far above the gates' base the waiting area starts, for arenas high up in a room whose gates reach
        /// down near its floor. The height and the reach below are counted from there.
        /// </summary>
        public float Raise { get; set; }

        /// <summary>
        /// How far past the left gate the waiting area's left edge stands; negative brings it inside. Each edge is
        /// set apart, since an arena need not be centred between its gates.
        /// </summary>
        public float WidenLeft { get; set; }

        /// <summary>How far past the right gate the waiting area's right edge stands; see <see cref="WidenLeft"/>.</summary>
        public float WidenRight { get; set; }

        /// <summary>
        /// Where the waiting area is set when no gates bound it: a point on its floor that stands for the gates,
        /// with the edges, base and height measured from it as they would be from the gates. Null when gates bound
        /// the area.
        /// </summary>
        public ArenaSpot Anchor { get; set; }

        /// <summary>
        /// The passage of the room before that a knight comes in through, for rooms that load their arena only
        /// for a knight that walked in that way; empty when the arena loads whatever the way in.
        /// </summary>
        public string From { get; set; } = "";
    }
}
