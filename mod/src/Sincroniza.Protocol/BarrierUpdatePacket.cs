using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Sent by a client when its knight starts or stops waiting at the start of a fight.
    /// </summary>
    public sealed class BarrierUpdatePacket : IPacketData {
        private const int MaxIdLength = 64;

        public string FightId { get; set; } = string.Empty;
        public bool Waiting { get; set; }
        /// <summary>Requests the current wait after room entry without changing the player's arrival.</summary>
        public bool Query { get; set; }
        /// <summary>The settled position of a waiting knight; the first one becomes everyone's point.</summary>
        public float X { get; set; }
        public float Y { get; set; }
        /// <summary>
        /// The client checked the arrival itself, as being between the arena's gates, so the knight may wait
        /// anywhere inside instead of beside whoever waited first.
        /// </summary>
        public bool InsideGates { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(FightId);
            packet.Write(Waiting);
            packet.Write(Query);
            packet.Write(X);
            packet.Write(Y);
            packet.Write(InsideGates);
        }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(MaxIdLength);
            Waiting = packet.ReadBool();
            Query = packet.ReadBool();
            X = packet.ReadFloat();
            Y = packet.ReadFloat();
            InsideGates = packet.ReadBool();
        }
    }
}
