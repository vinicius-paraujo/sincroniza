using System.Collections.Generic;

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

        /// <summary>The objects whose damage is divided by N.</summary>
        public List<string> Bosses { get; set; } = new List<string>();

        public List<BossTarget> Targets { get; set; } = new List<BossTarget>();

        public Displacement Displacement { get; set; } = Displacement.None;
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
