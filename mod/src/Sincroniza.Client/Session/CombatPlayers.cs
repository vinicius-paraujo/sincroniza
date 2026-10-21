using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Modding;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Session {
    public sealed class CombatPlayers : MonoBehaviour {
        private readonly CombatRoster _remote = new CombatRoster();
        private IClientAddonNetworkSender<PacketId> _sender;
        private INetClient _network;
        private CombatStatus _sent;
        private uint _sequence;

        // The spectator flow sets this before returning to the arena; visibility does not determine eligibility.
        public bool Spectating { get; set; }

        public CombatStatus LocalStatus {
            get {
                if (Spectating) return CombatStatus.Spectating;
                var hero = HeroController.instance;
                if (hero == null) return CombatStatus.Unknown;
                return hero.cState.dead || PlayerData.instance.health <= 0 ? CombatStatus.Dead : CombatStatus.Alive;
            }
        }

        public CombatStatus StatusOf(ushort id) => _remote.StatusOf(id);

        public static CombatPlayers Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver) {
            var host = new GameObject("Sincroniza Combat Players");
            DontDestroyOnLoad(host);
            var players = host.AddComponent<CombatPlayers>();
            players._sender = sender;
            players._network = api.NetClient;
            players.Register(api.ClientManager, receiver);
            return players;
        }

        private void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<CombatStatePacket>(PacketId.CombatState, packet => {
                if (manager.GetPlayer(packet.PlayerId) != null) {
                    _remote.Update(packet.PlayerId, (CombatStatus) packet.Status, packet.Sequence);
                }
            });
            manager.PlayerDisconnectEvent += player => { if (player != null) _remote.Remove(player.Id); };
            manager.DisconnectEvent += () => {
                _remote.Clear();
                _sent = CombatStatus.Unknown;
                Spectating = false;
            };
            manager.ConnectEvent += () => _sent = CombatStatus.Unknown;
            // Publish before the death animation, rather than waiting for its renderer to disappear.
            ModHooks.BeforePlayerDeadHook += () => Publish(CombatStatus.Dead);
        }

        private void Update() => Publish(LocalStatus);

        private void Publish(CombatStatus status) {
            if (!_network.IsConnected || status == CombatStatus.Unknown || status == _sent) return;
            _sent = status;
            _sender.SendSingleData(PacketId.CombatState, new CombatStatePacket { Status = (byte) status, Sequence = ++_sequence });
        }
    }
}
