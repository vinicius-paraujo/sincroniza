using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Sent by a client when its knight starts or stops waiting at the start of a fight.
    /// </summary>
    public sealed class BarrierUpdatePacket : IPacketData {
        private const int MaxIdLength = 64;

        public string FightId { get; set; } = string.Empty;
        public bool Waiting { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(FightId);
            packet.Write(Waiting);
        }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(MaxIdLength);
            Waiting = packet.ReadBool();
        }
    }
}
