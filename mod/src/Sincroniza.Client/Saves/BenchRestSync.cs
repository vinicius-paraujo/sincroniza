using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Saves
{
    // Shares a bench rest: the local rest is announced, and another player's rest resets this game's saved
    // room states. Rooms already loaded keep their objects until they load again, as after a rest in the game.
    public sealed class BenchRestSync
    {
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly INetClient _network;
        private readonly ILog _log;

        public BenchRestSync(IClientAddonNetworkSender<PacketId> sender, INetClient network, ILog log)
        {
            _sender = sender;
            _network = network;
            _log = log;
        }

        public void Register(IClientAddonNetworkReceiver<PacketId> receiver)
        {
            On.GameManager.ResetSemiPersistentItems += (original, game) =>
            {
                original(game);
                if (_network.IsConnected) _sender.SendSingleData(PacketId.BenchRest, new BenchRestPacket());
            };
            receiver.RegisterPacketHandler<BenchRestPacket>(PacketId.BenchRest, _ =>
            {
                // Only the saved states: resetting the loaded objects too would revive enemies in front of a player.
                SceneData.instance.ResetSemiPersistentItems();
                _log.Info("Another player rested; semi-persistent room states reset.");
            });
        }
    }
}
