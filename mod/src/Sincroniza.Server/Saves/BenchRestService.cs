using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Saves
{
    // One player's rest brings the semi-persistent room objects back for everyone.
    public sealed class BenchRestService
    {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;

        public BenchRestService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
        {
            _manager = manager;
            _sender = sender;
            _log = log;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<BenchRestPacket>(PacketId.BenchRest, (id, _) => Rested(id));
        }

        private void Rested(ushort id)
        {
            // The stored state goes first, so a player entering a room right after already finds it reset.
            _manager.ResetSemiPersistentItems();
            var others = _manager.Players.Where(player => player.Id != id).Select(player => player.Id).ToArray();
            if (others.Length > 0) _sender.SendSingleData(PacketId.BenchRest, new BenchRestPacket(), others);
            _log.Info($"Player {id} rested; semi-persistent room objects reset for {others.Length} other player(s).");
        }
    }
}
