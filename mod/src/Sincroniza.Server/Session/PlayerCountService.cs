using System;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Session
{
    /// <summary>
    /// Keeps N equal to the players connected to the server and tells every client when it changes.
    /// </summary>
    public sealed class PlayerCountService
    {
        private readonly ConnectedPlayers _players = new ConnectedPlayers();
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;
        private uint _sequence;

        public PlayerCountService(IServerAddonNetworkSender<PacketId> sender, ILog log)
        {
            _sender = sender;
            _log = log;
        }

        /// <summary>N, the number of connected players.</summary>
        public int Count => _players.Count;

        /// <summary>Raised with a player's id after it disconnects, before the new N is announced.</summary>
        public event Action<ushort> PlayerLeft;

        /// <summary>Raised with the new N whenever it changes.</summary>
        public event Action<int> CountChanged;

        public void Register(IServerManager serverManager)
        {
            // Players already present when the addon starts still count.
            foreach (var player in serverManager.Players)
            {
                _players.Add(player.Id);
            }

            serverManager.PlayerConnectEvent += player =>
            {
                // HKMP clears its roster on server shutdown without individual disconnect callbacks.
                // Reconcile before adding the new session so stale arrivals cannot inflate N.
                var current = new System.Collections.Generic.HashSet<ushort>(serverManager.Players.Select(p => p.Id));
                var changed = false;
                foreach (var stale in _players.Ids.Where(id => !current.Contains(id)).ToArray())
                {
                    changed |= _players.Remove(stale);
                    PlayerLeft?.Invoke(stale);
                }
                foreach (var id in current) changed |= _players.Add(id);
                changed |= _players.Add(player.Id);
                Update(changed);
            };
            serverManager.PlayerDisconnectEvent += player =>
            {
                var changed = _players.Remove(player.Id);
                // Features drop the player first, so a lower N never counts someone who already left.
                PlayerLeft?.Invoke(player.Id);
                Update(changed);
            };
        }

        /// <summary>
        /// Sends N to one client. The connect event fires before the new client can receive addon data,
        /// so each client also gets the count once it says hello.
        /// </summary>
        public void SendTo(ushort playerId)
        {
            _sender.SendSingleData(PacketId.PlayerCount, Packet(), playerId);
        }

        private void Update(bool changed)
        {
            if (!changed)
            {
                return;
            }

            _log.Info($"Connected players: {_players.Count}.");
            try
            {
                _sender.BroadcastSingleData(PacketId.PlayerCount, Packet());
            }
            catch (System.InvalidOperationException)
            {
                // While the server stops, HKMP still reports departures but can no longer send. The exception
                // would skip the other services' disconnect handlers, such as the wallet's.
                _log.Info("Player count not broadcast: the server is stopping.");
            }
            CountChanged?.Invoke(_players.Count);
        }

        private PlayerCountPacket Packet() =>
            new PlayerCountPacket { Count = (ushort)_players.Count, Sequence = ++_sequence };
    }
}
