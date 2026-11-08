using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Session {
    // A player's Helper is drawn by every other game, which only learns of it here.
    public sealed class HelperService {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;

        public HelperService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender) {
            _manager = manager;
            _sender = sender;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<HelperPacket>(PacketId.Helper, Relay);
        }

        private void Relay(ushort id, HelperPacket packet) {
            packet.Player = id;
            // Only players in the same room can see it; the others would draw it in a room they are not in.
            var others = _manager.Players.Where(player => player.Id != id && player.CurrentScene == packet.Scene).Select(player => player.Id).ToArray();
            if (others.Length > 0) _sender.SendSingleData(PacketId.Helper, packet, others);
        }
    }
}
