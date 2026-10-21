using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// A player is about to sit on a bench and asks the server for a seat. The server answers with a
    /// <see cref="SeatAssignedPacket"/>, so two players sitting at once never take the same seat.
    /// </summary>
    public sealed class SeatRequestPacket : IPacketData {
        private const int MaxBenchLength = 192;

        /// <summary>The scene and the bench object, which together identify the bench.</summary>
        public string Bench { get; set; } = string.Empty;

        public byte SeatCount { get; set; }

        /// <summary>-1 when the player arrived from the left, 1 from the right or when already seated.</summary>
        public sbyte ArrivalSide { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Bench);
            packet.Write(SeatCount);
            packet.Write((byte) ArrivalSide);
        }

        public void ReadData(IPacket packet) {
            Bench = packet.ReadString(MaxBenchLength);
            SeatCount = packet.ReadByte();
            ArrivalSide = (sbyte) packet.ReadByte();
        }
    }

    /// <summary>The seat the server gave to the requesting player: 0 is the centre, negative seats are to the left.</summary>
    public sealed class SeatAssignedPacket : IPacketData {
        private const int MaxBenchLength = 192;

        public string Bench { get; set; } = string.Empty;
        public sbyte Seat { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Bench);
            packet.Write((byte) Seat);
        }

        public void ReadData(IPacket packet) {
            Bench = packet.ReadString(MaxBenchLength);
            Seat = (sbyte) packet.ReadByte();
        }
    }

    /// <summary>The player got up, so their seat is free again.</summary>
    public sealed class SeatReleasePacket : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        // The sender is the whole message.
        public void WriteData(IPacket packet) => packet.Write(true);

        public void ReadData(IPacket packet) => packet.ReadBool();
    }
}
