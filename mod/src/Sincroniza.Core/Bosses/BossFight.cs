using System.Collections.Generic;

namespace Sincroniza.Core.Bosses
{
    /// <summary>
    /// Everything the mod needs to know about one boss fight. Each fight is described by data,
    /// so adding a boss never changes the code of the others.
    /// </summary>
    public sealed class BossFight
    {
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
}
