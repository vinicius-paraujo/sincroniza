using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Benches;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Benches
{
    // Hands out bench seats. Leaving the scene or the session frees the player's seat.
    public sealed class SeatService
    {
        private readonly BenchOccupancy _occupancy = new BenchOccupancy();
        private readonly IServerAddonNetworkSender<PacketId> _sender;

        public SeatService(IServerAddonNetworkSender<PacketId> sender)
        {
            _sender = sender;
        }

        public void Register(IServerManager manager, IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<SeatRequestPacket>(PacketId.SeatRequest, (id, packet) =>
            {
                var seat = _occupancy.Claim(packet.Bench, id, packet.SeatCount, packet.ArrivalSide);
                _sender.SendSingleData(PacketId.SeatAssigned, new SeatAssignedPacket { Bench = packet.Bench, Seat = (sbyte)seat }, id);
            });
            receiver.RegisterPacketHandler<SeatReleasePacket>(PacketId.SeatRelease, (id, _) => _occupancy.Release(id));
            manager.PlayerLeaveSceneEvent += player => _occupancy.Release(player.Id);
            manager.PlayerDisconnectEvent += player => _occupancy.Release(player.Id);
        }
    }
}
