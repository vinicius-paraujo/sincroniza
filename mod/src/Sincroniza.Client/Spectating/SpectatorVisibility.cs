using System.Collections.Generic;
using Hkmp.Api.Client;
using Sincroniza.Client.Session;
using Sincroniza.Core.Session;
using UnityEngine;

namespace Sincroniza.Client.Spectating {
    public sealed class SpectatorVisibility {
        private readonly Dictionary<ushort, GameObject> _hidden = new Dictionary<ushort, GameObject>();
        private readonly IClientManager _manager;
        private readonly CombatPlayers _combat;

        public SpectatorVisibility(IClientManager manager, CombatPlayers combat) {
            _manager = manager;
            _combat = combat;
            manager.PlayerDisconnectEvent += player => { if (player != null) _hidden.Remove(player.Id); };
            manager.DisconnectEvent += () => _hidden.Clear();
        }

        public void Apply() {
            foreach (var player in _manager.Players) {
                var container = player.PlayerContainer;
                if (container == null) continue;
                if (_combat.StatusOf(player.Id) == CombatStatus.Spectating) {
                    _hidden[player.Id] = container;
                    if (container.activeSelf) container.SetActive(false);
                } else if (_hidden.TryGetValue(player.Id, out var previous)) {
                    // HKMP pools containers; never reactivate an old container after it has been recycled.
                    if (previous == container && player.IsInLocalScene) container.SetActive(true);
                    _hidden.Remove(player.Id);
                }
            }
        }
    }
}
