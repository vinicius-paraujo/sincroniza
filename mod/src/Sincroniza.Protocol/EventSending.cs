using Hkmp.Api.Client.Networking;
using Hkmp.Api.Server.Networking;

namespace Sincroniza.Protocol;

/// <summary>
/// Sends a <see cref="ReliablePacket"/> as part of a collection. HKMP keeps one slot per packet id for single data,
/// so a second event of the same id queued before the next send would take the first one's place; in a collection
/// both are sent, in order. <see cref="PacketFactory"/> reads every reliable packet as a collection to match.
/// </summary>
public static class EventSending
{
    public static void SendEvent<T>(this IClientAddonNetworkSender<PacketId> sender, PacketId id, T packet)
        where T : ReliablePacket, new() => sender.SendCollectionData(id, packet);

    public static void SendEvent<T>(this IServerAddonNetworkSender<PacketId> sender, PacketId id, T packet, params ushort[] players)
        where T : ReliablePacket, new() => sender.SendCollectionData(id, packet, players);

    public static void BroadcastEvent<T>(this IServerAddonNetworkSender<PacketId> sender, PacketId id, T packet)
        where T : ReliablePacket, new() => sender.BroadcastCollectionData(id, packet);
}
