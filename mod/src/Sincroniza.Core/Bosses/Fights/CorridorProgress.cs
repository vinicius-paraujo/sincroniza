using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses.Fights
{
    /// <summary>
    /// How far the group has come along a corridor of gates on the way to a fight. Stretch k lies between gate k
    /// and gate k+1; the last stretch is the arena. Gate k shuts once every player stands in stretch k, and only
    /// then may anyone go on to the next stretch. Someone giving up sends everyone back to the start, so the
    /// corridor begins again with every gate open.
    /// </summary>
    public sealed class CorridorProgress
    {
        /// <summary>A knight before the first gate, or not in the room.</summary>
        public const int Outside = -1;

        private readonly Dictionary<ushort, int> _stretch = new Dictionary<ushort, int>();

        public CorridorProgress(string fightId, string scene, int gates) { FightId = fightId; Scene = scene; Gates = gates; }

        public string FightId { get; }
        public string Scene { get; }
        public int Gates { get; }

        /// <summary>How many gates have shut, from the first.</summary>
        public int Closed { get; private set; }

        /// <summary>Counts the times the corridor started over, so every game can tell a new start from an old state.</summary>
        public uint Round { get; private set; }

        public void Report(ushort player, int stretch) => _stretch[player] = stretch;

        /// <returns>Whether another gate shuts: everyone, as listed, stands in the stretch behind it.</returns>
        public bool Update(IEnumerable<ushort> everyone)
        {
            var players = everyone.ToList();
            if (Closed >= Gates || players.Count == 0) return false;
            if (!players.All(player => _stretch.TryGetValue(player, out var at) && at == Closed)) return false;
            Closed++;
            return true;
        }

        public void StartOver()
        {
            Closed = 0;
            Round++;
            _stretch.Clear();
        }
    }
}
