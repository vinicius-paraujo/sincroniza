namespace Sincroniza.Core.Bosses
{
    /// <summary>
    /// One way a fight begins: a state machine leaving a state through an event.
    /// Holding that event keeps the room open until every player has arrived.
    /// </summary>
    public sealed class FightStart
    {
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
}
