using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Bosses {
    // Each game keeps its own false spell, so the others in the room only learn from here that one was taken.
    public sealed class FalseSpellService {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;

        public FalseSpellService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender) {
            _manager = manager;
            _sender = sender;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<FalseSpellPacket>(PacketId.FalseSpell, Relay);
        }

        private void Relay(ushort id, FalseSpellPacket packet) {
            packet.Player = id;
            var others = _manager.Players.Where(player => player.Id != id && player.CurrentScene == packet.Scene).Select(player => player.Id).ToArray();
            if (others.Length > 0) _sender.SendSingleData(PacketId.FalseSpell, packet, others);
        }
    }
}
