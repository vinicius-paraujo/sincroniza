using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Collection;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Collection;

/// <summary>
/// Gives each item source of the shared world to one copy. A copy asks before the game applies the pickup; the
/// first request takes the source and the others are denied, so a shard touched by three players counts once.
/// The source is then recorded as taken in the shared save, which also keeps it gone in later sessions.
/// </summary>
public sealed class SourceGrantService
{
    private readonly SourceGrants _grants = new SourceGrants();
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly ILog _log;
    private readonly CounterService _counters;

    public SourceGrantService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log, CounterService counters)
    {
        _manager = manager; _sender = sender; _log = log; _counters = counters;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver) =>
        receiver.RegisterPacketHandler<SourcePacket>(PacketId.SourceRequest, Request);

    private void Request(ushort player, SourcePacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (current == null || string.IsNullOrEmpty(packet.Scene) || string.IsNullOrEmpty(packet.Id)
            || string.IsNullOrEmpty(current.AuthKey)) return;
        // A request from another room cannot be a pickup the player is making.
        if (current.CurrentScene != packet.Scene)
        {
            Reply(player, packet, false, null);
            return;
        }

        GrantReply reply = _grants.Request(packet.Scene, packet.Id, current.AuthKey, _manager.IsSharedItemTaken(packet.Id, packet.Scene));
        _log.Info($"Source {packet.Scene}/{packet.Id} requested by {current.Username}: {reply}.");
        // The gain is applied in the same step as the grant, so a connection lost in between cannot lose it. Keyed by
        // the source, a grant repeated to its owner gets the same counters back without counting again.
        CounterResult gain = reply == GrantReply.Denied || packet.Gain == SourcePacket.NoGain
            ? null
            : _counters.Apply(packet.Scene + "/" + packet.Id, packet.Gain);
        Reply(player, packet, reply != GrantReply.Denied, gain);
        if (reply != GrantReply.First) return;

        // Objects outside the shared save are still granted once in this session, but are not recorded.
        if (!_manager.TakeSharedItem(packet.Id, packet.Scene, player))
            _log.Info($"Source {packet.Scene}/{packet.Id} is not kept in the shared save; granted for this session only.");
        var taken = new SourcePacket { Scene = packet.Scene, Id = packet.Id };
        foreach (IServerPlayer other in _manager.Players)
        {
            if (other.Id != player) _sender.SendEvent(PacketId.SourceTaken, taken, other.Id);
        }
    }

    private void Reply(ushort player, SourcePacket packet, bool granted, CounterResult gain) =>
        _sender.SendEvent(PacketId.SourceReply, new SourceReplyPacket
        {
            Scene = packet.Scene,
            Id = packet.Id,
            Granted = granted,
            Before = gain?.Before,
            Version = gain?.Version ?? 0,
        }, player);
}
