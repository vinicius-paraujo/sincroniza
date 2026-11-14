using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses {
    /// <summary>
    /// Everything the mod needs to know about one boss fight. Each fight is described by data,
    /// so adding a boss never changes the code of the others.
    /// </summary>
    public sealed class BossFight {
        /// <summary>A stable identifier, such as "false-knight".</summary>
        public string Id { get; set; }

        /// <summary>The boss's name, for logs only; players see the game's own texts.</summary>
        public string Name { get; set; }

        /// <summary>The scenes loaded during the fight: the room and, when the game splits it, the boss scene.</summary>
        public List<string> Scenes { get; set; } = new List<string>();

        /// <summary>The ways the fight can begin. The barrier holds whichever happens first.</summary>
        public List<FightStart> Starts { get; set; } = new List<FightStart>();

        /// <summary>
        /// Once someone waits, the others arrive by walking into the area around them. False when each player
        /// must act on their own: hit the boss, accept a challenge or use the dream nail.
        /// </summary>
        public bool AreaArrival { get; set; }

        /// <summary>Each player must hit the boss locally before its waking event is released.</summary>
        public bool RequiresHit { get; set; }

        public FightEnd End { get; set; }

        /// <summary>The objects whose damage is divided by the difficulty factor, which grows with the number of players.</summary>
        public List<string> Bosses { get; set; } = new List<string>();

        /// <summary>
        /// Enemies that already stand in the arena before it begins but are not tied to it by the game, so nothing
        /// else marks them as part of the fight. They cannot be hurt while the start is held.
        /// </summary>
        public List<string> ArenaEnemies { get; set; } = new List<string>();

        /// <summary>
        /// Objects of the room that ignore one event until a moment of the fight: a prize that would let a player
        /// take it and leave without fighting, or a trap a player could spring on the enemies before the others
        /// arrive.
        /// </summary>
        public List<FightLock> Locks { get; set; } = new List<FightLock>();

        public List<BossTarget> Targets { get; set; } = new List<BossTarget>();

        public Displacement Displacement { get; set; } = Displacement.None;

        /// <summary>
        /// Keeps a waiting knight inside the arena with Sincroniza's own gates instead of holding it in place.
        /// Null for fights that still freeze the knight while it waits.
        /// </summary>
        public WaitGateSettings WaitGate { get; set; }

        /// <summary>
        /// Objects that pose as a knight before the fight, in its rooms or the ones on the way to it. Each one takes
        /// the look and the name of a player the server draws, the same for everyone.
        /// </summary>
        public List<MimicSpot> Mimics { get; set; } = new List<MimicSpot>();

        /// <summary>
        /// Triggers on the way to the fight that each shut a gate behind the knight crossing them. The gates are
        /// shared, so a knight ahead would shut out the others; each gate shuts only once every player has passed it.
        /// </summary>
        public List<string> Corridor { get; set; } = new List<string>();

        /// <summary>
        /// State machines that must run after the other machines of their object, as they do in the game. Two
        /// machines that set the same velocity every frame depend on that order, and HKMP switching an enemy's
        /// machines off and on can turn it around.
        /// </summary>
        public List<LateMachine> LateMachines { get; set; } = new List<LateMachine>();

    }

    /// <summary>An object posing as a knight, by the scene it stands in and its name there.</summary>
    public sealed class MimicSpot {
        public string Scene { get; set; }
        public string Object { get; set; }

        /// <summary>The key the server draws by, the same in every game.</summary>
        public string Key => Scene + "/" + Object;
    }

    /// <summary>Where a knight that gives up waiting is walked back to: the room's entrance, short of the fight.</summary>
    public sealed class WaitGateSettings {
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
        public List<RetreatPoint> PathOf(RetreatSide side) {
            var path = side == RetreatSide.Left ? LeftPath : side == RetreatSide.Right ? RightPath : Path;
            return path ?? new List<RetreatPoint>();
        }

        public void SetPath(RetreatSide side, List<RetreatPoint> path) {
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
        public List<RetreatPoint> PathFor(RetreatSide entered) {
            var other = entered == RetreatSide.Left ? RetreatSide.Right : RetreatSide.Left;
            foreach (var side in new[] { entered, RetreatSide.Single, other }) {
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

    /// <summary>Which way out of an arena: the only one, or the one for knights that came in from a side.</summary>
    public enum RetreatSide { Single, Left, Right }

    public static class RetreatSides {
        /// <summary>The side of the arena a knight came in from, by where the door it entered through stands.</summary>
        public static RetreatSide Entered(float doorX, float arenaCentreX) => doorX < arenaCentreX ? RetreatSide.Left : RetreatSide.Right;
    }

    /// <summary>The waiting area between a fight's gates: who stands in it counts as waiting.</summary>
    public static class WaitArea {
        /// <summary>A knight stands a little below the gates' lowest edge when a gate sits on a step.</summary>
        public const float Floor = 1f;

        public static bool Contains(float left, float right, float bottom, float height, float x, float y, float below = Floor, float raise = 0f, float widenLeft = 0f, float widenRight = 0f) =>
            Inside(left - widenLeft, right + widenRight, bottom + raise, height, x, y, below);

        /// <summary>How far each side of a single standing gate the area begins, before the editor widens it.</summary>
        public const float SingleGateHalfWidth = 4f;

        /// <summary>
        /// Whether a gate is one of those listed. A name alone matches a gate of that name in the room or its boss
        /// part; "scene/name" matches only the one in that scene, for rooms that hold another gate of the same name
        /// elsewhere, such as a grub's.
        /// </summary>
        public static bool Names(IEnumerable<string> listed, string scene, string name) =>
            listed.Any(entry => entry == name || entry == scene + "/" + name);

        /// <summary>
        /// The starting left, right and base of an arena shut by one gate and its walls. A standing gate is only one
        /// end of the arena, so the area begins as a span around it for the editor to move and widen. A lid over
        /// the arena spans it, but the knights wait on the floor beneath, which is where the base belongs.
        /// </summary>
        public static (float Left, float Right, float Bottom) SingleGate(float xMin, float xMax, float yMin, float yMax, float? floorBelow) {
            if (xMax - xMin <= yMax - yMin) {
                var middle = (xMin + xMax) / 2f;
                return (middle - SingleGateHalfWidth, middle + SingleGateHalfWidth, yMin);
            }
            return (xMin, xMax, floorBelow ?? yMin);
        }

        private static bool Inside(float left, float right, float bottom, float height, float x, float y, float below) =>
            left < right && x > left && x < right && y > bottom - below && (height < 0f || y < bottom + height);
    }

    public sealed class BossTarget {
        public string Object { get; set; }
        public string Fsm { get; set; }
        public List<string> Variables { get; set; } = new List<string>();
        public List<string> SelectStates { get; set; } = new List<string>();
    }

    /// <summary>
    /// One way a fight begins: a state machine leaving a state through an event.
    /// Holding that event keeps the room open until every player has arrived.
    /// </summary>
    public sealed class FightStart {
        public string Object { get; set; }
        public string Fsm { get; set; }
        public string FromState { get; set; }
        public string Event { get; set; }
        /// <summary>Native cleanup or idle state used after cancellation; defaults to FromState.</summary>
        public string RearmState { get; set; }
        /// <summary>False for a native route that must be cleaned up without confirming this player's arrival.</summary>
        public bool CountsArrival { get; set; } = true;

        /// <summary>
        /// An event that leaves the same state as the start and ends the encounter without a fight, such as the
        /// arena's enemy dying before anyone walks in. It passes the hold so the room resolves as the game would;
        /// otherwise it would be swallowed and the released fight would wait for an enemy that is already gone.
        /// </summary>
        public string EarlyEnd { get; set; }

        /// <summary>
        /// The trigger area that wakes this start, when it belongs to a boss HKMP keeps on the scene host only.
        /// Elsewhere the boss is a copy whose state machine never runs, so no other player could set it off; and on
        /// the scene host another player's body sets it off too. A start with a sensor counts a player as arrived
        /// only when that player's own knight stands in the area.
        /// </summary>
        public string Sensor { get; set; }
    }

    /// <summary>When a lock lets its event through again.</summary>
    public enum LockUntil {
        /// <summary>Once the fight has begun for everyone: its start has left its first state and is no longer held.</summary>
        Start,

        /// <summary>Once the fight's end state has been reached.</summary>
        End,
    }

    /// <summary>A state machine of an object, by the object's name and the machine's.</summary>
    public sealed class LateMachine {
        public string Object { get; set; }
        public string Fsm { get; set; }
    }

    public sealed class FightLock {
        /// <summary>The object whose state machines ignore the event.</summary>
        public string Object { get; set; }

        /// <summary>The event that is dropped, such as the hit that breaks the object.</summary>
        public string Event { get; set; }

        public LockUntil Until { get; set; }
    }

    public enum FightEndKind {
        /// <summary>The fight ends when a state machine enters a state.</summary>
        FsmState,

        /// <summary>The fight ends when every boss object is defeated.</summary>
        BossesDefeated,
    }

    public sealed class FightEnd {
        public FightEndKind Kind { get; set; }
        public string Object { get; set; }
        public string Fsm { get; set; }
        public string State { get; set; }
    }

    /// <summary>
    /// What happens to the players' positions when the fight ends.
    /// </summary>
    public enum Displacement {
        /// <summary>Everyone stays in the room.</summary>
        None,
    }
}
