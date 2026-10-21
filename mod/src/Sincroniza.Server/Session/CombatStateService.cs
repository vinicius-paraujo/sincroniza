using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Session {
    public sealed class CombatStateService {
        private readonly CombatRoster _reported = new CombatRoster();
        private readonly CombatRoster _announced = new CombatRoster();
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private uint _sequence;
        public event System.Action<ushort, CombatStatus> StateChanged;

        public CombatStateService(IServerAddonNetworkSender<PacketId> sender) {
            _sender = sender;
        }

        public void Register(IServerManager manager, IServerAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<CombatStatePacket>(PacketId.CombatState, (id, packet) => {
                if (!manager.TryGetPlayer(id, out _) || !_reported.Update(id, (CombatStatus) packet.Status, packet.Sequence)) return;

                // The authenticated connection owns the report; a client cannot name another player.
                _announced.Update(id, (CombatStatus) packet.Status, ++_sequence);
                _sender.BroadcastSingleData(PacketId.CombatState, Packet(id, _announced.Players[id]));
                StateChanged?.Invoke(id, (CombatStatus) packet.Status);
            });
            manager.PlayerDisconnectEvent += player => {
                _reported.Remove(player.Id);
                _announced.Remove(player.Id);
            };
        }

        public void SendTo(ushort id) {
            foreach (var player in _announced.Players) {
                _sender.SendSingleData(PacketId.CombatState, Packet(player.Key, player.Value), id);
            }
        }

        private static CombatStatePacket Packet(ushort id, CombatState state) => new CombatStatePacket {
            PlayerId = id, Status = (byte) state.Status, Sequence = state.Sequence,
        };
    }
}
