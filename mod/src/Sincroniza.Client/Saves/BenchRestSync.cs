using System;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Saves;

// Shares a bench rest: the local rest is announced, and another player's rest resets this game's saved
// room states. Rooms already loaded keep their objects until they load again, as after a rest in the game.
public sealed class BenchRestSync
{
    private readonly IClientAddonNetworkSender<PacketId> _sender;
    private readonly INetClient _network;
    private readonly ILog _log;
    private readonly Func<bool> _satDown;

    public BenchRestSync(IClientAddonNetworkSender<PacketId> sender, INetClient network, ILog log, Func<bool> satDown)
    {
        _sender = sender;
        _network = network;
        _log = log;
        _satDown = satDown;
    }

    public void Register(IClientAddonNetworkReceiver<PacketId> receiver)
    {
        On.GameManager.ResetSemiPersistentItems += (original, game) =>
        {
            original(game);
            // The game also resets on death and when it places the knight on a bench already sitting, after a respawn,
            // a loaded save or joining; only a rest the player chose is shared.
            if (!_network.IsConnected || !_satDown()) return;
            _sender.SendSingleData(PacketId.BenchRest, new BenchRestPacket());
            _log.Info("Rested at a bench; announced to the other players.");
        };
        receiver.RegisterPacketHandler<BenchRestPacket>(PacketId.BenchRest, _ =>
        {
            // Only the saved states: resetting the loaded objects too would revive enemies in front of a player.
            SceneData.instance.ResetSemiPersistentItems();
            _log.Info("Another player rested; semi-persistent room states reset.");
        });
    }
}
