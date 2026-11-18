using System.Collections.Generic;
using Hkmp.Api.Client;
using Sincroniza.Client.Session;
using Sincroniza.Core.Session;
using UnityEngine;

namespace Sincroniza.Client.Spectating
{
    public sealed class SpectatorVisibility
    {
        private readonly HashSet<ushort> _hidden = new HashSet<ushort>();
        private readonly IClientManager _manager;
        private readonly CombatPlayers _combat;

        public SpectatorVisibility(IClientManager manager, CombatPlayers combat)
        {
            _manager = manager;
            _combat = combat;
            manager.PlayerDisconnectEvent += player => { if (player != null) _hidden.Remove(player.Id); };
            manager.DisconnectEvent += () => _hidden.Clear();
        }

        public void Apply()
        {
            foreach (var player in _manager.Players)
            {
                if (!player.IsInLocalScene)
                {
                    // HKMP hides the container on leaving and activates it again on the next entry.
                    _hidden.Remove(player.Id);
                    continue;
                }
                var container = player.PlayerContainer;
                if (container == null) continue;
                // A spectator stops spectating when the fight ends but stays in the arena until its bench
                // respawn loads; it remains hidden until it leaves, or its body would flash before the bench.
                if (_combat.StatusOf(player.Id) == CombatStatus.Spectating) _hidden.Add(player.Id);
                if (_hidden.Contains(player.Id) && container.activeSelf) container.SetActive(false);
            }
        }
    }
}
