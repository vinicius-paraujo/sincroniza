using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Collection;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Collection;

/// <summary>
/// Sells each item a shop offers once to only one copy. Two players with the same shop open could otherwise both buy
/// the single key or notch it offers, both paying and both getting it. A copy asks before anything is paid, and only
/// the first request goes on; the game's own mark of the bought item then keeps it off the shelves.
/// </summary>
public sealed class PurchaseService
{
    private readonly SourceGrants _grants = new SourceGrants();
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly ILog _log;

    public PurchaseService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
    {
        _manager = manager; _sender = sender; _log = log;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver) =>
        receiver.RegisterPacketHandler<PurchasePacket>(PacketId.PurchaseRequest, Request);

    private void Request(ushort player, PurchasePacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (current == null || string.IsNullOrEmpty(packet.Scene) || string.IsNullOrEmpty(packet.Item)
            || string.IsNullOrEmpty(current.AuthKey)) return;
        // Bought in a past session, the item is no longer on the shelves, so only this session's buyers are kept.
        GrantReply reply = _grants.Request(packet.Scene, packet.Item, current.AuthKey, false);
        _log.Info($"Purchase of {packet.Item} at {packet.Scene} requested by {current.Username}: {reply}.");
        _sender.SendEvent(PacketId.PurchaseReply, new PurchaseReplyPacket
        {
            Scene = packet.Scene,
            Item = packet.Item,
            Granted = reply != GrantReply.Denied,
        }, player);
    }
}
