using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses.Fights
{
    /// <summary>
    /// Which player each mimic poses as. Every game must show the same one, so the server draws it once per mimic
    /// and keeps it for the session; each mimic is drawn on its own, so the look changes from one to the next.
    /// </summary>
    public sealed class MimicDraw
    {
        private readonly Dictionary<string, ushort> _drawn = new Dictionary<string, ushort>(StringComparer.Ordinal);
        private readonly Random _random;

        public MimicDraw(Random random) { _random = random; }

        /// <returns>The player the mimic poses as, or null with nobody to draw from.</returns>
        public ushort? For(string mimic, IReadOnlyCollection<ushort> players)
        {
            if (players == null || players.Count == 0) return null;
            // A drawn player who is still here keeps the part, so games asking later see the same knight.
            if (_drawn.TryGetValue(mimic, out var kept) && players.Contains(kept)) return kept;
            var drawn = players.ElementAt(_random.Next(players.Count));
            _drawn[mimic] = drawn;
            return drawn;
        }

        /// <summary>A player who left can no longer be copied; their mimics are drawn again when next asked for.</summary>
        public void Forget(ushort player)
        {
            foreach (var mimic in _drawn.Where(entry => entry.Value == player).Select(entry => entry.Key).ToList()) _drawn.Remove(mimic);
        }
    }
}
