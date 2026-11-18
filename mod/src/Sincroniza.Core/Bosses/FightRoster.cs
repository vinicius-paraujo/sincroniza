using System.Collections.Generic;

namespace Sincroniza.Core.Bosses
{
    public sealed class FightRoster
    {
        private readonly HashSet<ushort> _eligible = new HashSet<ushort>();
        private bool _localEligible;
        private bool _withdrewLocally;
        private uint _sequence;
        public string FightId { get; private set; }
        public string Scene { get; private set; }
        public uint Instance { get; private set; }
        public int InitialCount { get; private set; }
        public bool Active { get; private set; }
        public bool InScene(string scene) => Active && Scene == scene;
        public bool LocalCanFight(string scene) => !InScene(scene) || (_localEligible && !_withdrewLocally);
        public bool CanFight(ushort id, string scene) => !InScene(scene) || _eligible.Contains(id);

        public bool Update(string fightId, string scene, uint instance, uint sequence, int initialCount,
            bool active, bool localEligible, IEnumerable<ushort> eligible)
        {
            if (sequence <= _sequence) return false;
            if (instance != Instance || !active) _withdrewLocally = false;
            _sequence = sequence; FightId = fightId; Scene = scene; Instance = instance;
            InitialCount = initialCount; Active = active; _localEligible = localEligible;
            _eligible.Clear(); foreach (var id in eligible) _eligible.Add(id);
            return true;
        }

        // Close the reentry window before the server's departure acknowledgement arrives.
        public void LeaveLocally(string scene) { if (InScene(scene)) _withdrewLocally = true; }
        public void Clear()
        {
            _sequence = 0; Instance = 0; Active = false; _withdrewLocally = false;
            Scene = FightId = null; InitialCount = 0; _eligible.Clear();
        }
    }
}
