using System;
using System.Collections.Generic;
using Sincroniza.Core.Session;

namespace Sincroniza.Core.Bosses
{
    public sealed class FightParticipants
    {
        private readonly HashSet<ushort> _participants;
        private readonly HashSet<ushort> _alive;

        public FightParticipants(IEnumerable<ushort> participants)
        {
            _participants = new HashSet<ushort>(participants);
            if (_participants.Count == 0) throw new ArgumentException("A fight needs participants.", nameof(participants));
            _alive = new HashSet<ushort>(_participants);
            InitialCount = _participants.Count;
        }

        public int InitialCount { get; }
        public IEnumerable<ushort> Eligible => _alive;
        public bool CanFight(ushort id) => Active && _alive.Contains(id);

        public bool Active { get; private set; } = true;
        public bool Victory { get; private set; }
        public bool Contains(ushort id) => _participants.Contains(id);

        // A departure forfeits this attempt. Later Alive reports cannot restore eligibility.
        public bool LeaveArena(ushort id)
        {
            if (!Active || !_alive.Remove(id)) return false;
            EndIfEmpty();
            return true;
        }

        public bool Report(ushort id, CombatStatus status)
        {
            if (!Active || (status != CombatStatus.Dead && status != CombatStatus.Spectating)) return false;
            _alive.Remove(id);
            return EndIfEmpty();
        }

        public bool Disconnect(ushort id)
        {
            _participants.Remove(id);
            _alive.Remove(id);
            return Active && EndIfEmpty();
        }

        // Ends a fight whose end never arrived, so a new fight can start.
        public bool Abandon()
        {
            if (!Active) return false;
            Active = false;
            return true;
        }

        public bool Complete()
        {
            if (!Active) return false;
            Active = false;
            Victory = true;
            return true;
        }

        private bool EndIfEmpty()
        {
            if (_alive.Count != 0) return false;
            Active = false;
            return true;
        }
    }
}
