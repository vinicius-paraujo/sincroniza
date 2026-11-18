using System;
using System.Collections;
using Hkmp.Api.Client.Networking;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Benches
{
    // The server owns occupancy, so a delayed assignment must not be replaced with a local centre seat.
    public sealed class SeatRequester
    {
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly INetClient _network;
        private string _pendingBench;
        private Action<int> _pending;

        public SeatRequester(IClientAddonNetworkSender<PacketId> sender, INetClient network)
        {
            _sender = sender;
            _network = network;
        }

        public void Register(IClientAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<SeatAssignedPacket>(PacketId.SeatAssigned, packet =>
            {
                if (packet.Bench == _pendingBench) Answer(packet.Seat);
            });
        }

        public IEnumerator Request(string bench, int seatCount, int arrivalSide, Action<int> seated)
        {
            if (!_network.IsConnected || seatCount <= 1)
            {
                seated(0);
                yield break;
            }

            _pendingBench = bench;
            _pending = seated;
            _sender.SendSingleData(PacketId.SeatRequest, new SeatRequestPacket
            {
                Bench = bench,
                SeatCount = (byte)seatCount,
                ArrivalSide = (sbyte)arrivalSide,
            });
            while (_pending != null && _network.IsConnected) yield return null;
            Answer(0);
        }

        public void Release()
        {
            if (_network.IsConnected) _sender.SendSingleData(PacketId.SeatRelease, new SeatReleasePacket());
        }

        private void Answer(int seat)
        {
            var pending = _pending;
            _pending = null;
            _pendingBench = null;
            pending?.Invoke(seat);
        }
    }
}
