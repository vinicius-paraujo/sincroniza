using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;

namespace Sincroniza.Server.Session
{
    /// <summary>The players standing in a given room, for packets that only make sense to the people who can see them.</summary>
    internal static class RoomPlayers
    {
        public static IEnumerable<IServerPlayer> InRoom(this IServerManager manager, string scene) =>
            manager.Players.Where(player => player.CurrentScene == scene);

        /// <summary>Everyone else in the sender's room: the sender already shows what it reported.</summary>
        public static IEnumerable<ushort> OthersInRoom(this IServerManager manager, ushort sender, string scene) =>
            manager.InRoom(scene).Where(player => player.Id != sender).Select(player => player.Id);
    }
}
