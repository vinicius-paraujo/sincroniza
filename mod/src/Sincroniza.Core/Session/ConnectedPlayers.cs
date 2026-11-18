using System.Collections.Generic;

namespace Sincroniza.Core.Session
{
    /// <summary>
    /// The players connected to the server. Its count is N, the number every balancing and waiting rule uses.
    /// </summary>
    public sealed class ConnectedPlayers
    {
        private readonly HashSet<ushort> _ids = new HashSet<ushort>();

        public int Count => _ids.Count;

        public IEnumerable<ushort> Ids => _ids;

        /// <returns>Whether N changed; a repeated connection of the same player does not count twice.</returns>
        public bool Add(ushort playerId) => _ids.Add(playerId);

        /// <returns>Whether N changed; a disconnection of an unknown player is ignored.</returns>
        public bool Remove(ushort playerId) => _ids.Remove(playerId);
    }
}
