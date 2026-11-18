using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// A player is about to sit on a bench and asks the server for a seat. The server answers with a
    /// <see cref="SeatAssignedPacket"/>, so two players sitting at once never take the same seat.
    /// </summary>
    public sealed class SeatRequestPacket : ReliablePacket
    {
        /// <summary>The scene and the bench object, which together identify the bench.</summary>
        public string Bench { get; set; } = string.Empty;

        public byte SeatCount { get; set; }

        /// <summary>-1 when the player arrived from the left, 1 from the right or when already seated.</summary>
        public sbyte ArrivalSide { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(Bench);
            packet.Write(SeatCount);
            packet.Write((byte)ArrivalSide);
        }

        public override void ReadData(IPacket packet)
        {
            Bench = packet.ReadString(PacketLimits.Bench);
            SeatCount = packet.ReadByte();
            ArrivalSide = (sbyte)packet.ReadByte();
        }
    }

    /// <summary>The seat the server gave to the requesting player: 0 is the centre, negative seats are to the left.</summary>
    public sealed class SeatAssignedPacket : ReliablePacket
    {
        public string Bench { get; set; } = string.Empty;
        public sbyte Seat { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(Bench);
            packet.Write((byte)Seat);
        }

        public override void ReadData(IPacket packet)
        {
            Bench = packet.ReadString(PacketLimits.Bench);
            Seat = (sbyte)packet.ReadByte();
        }
    }

    /// <summary>The player got up, so their seat is free again.</summary>
    public sealed class SeatReleasePacket : ReliablePacket
    {
        // The sender is the whole message.
        public override void WriteData(IPacket packet) => packet.Write(true);

        public override void ReadData(IPacket packet) => packet.ReadBool();
    }
}
