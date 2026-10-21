using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    public sealed class CombatStatePacket : IPacketData {
        public ushort PlayerId { get; set; }
        public byte Status { get; set; }
        public uint Sequence { get; set; }

        public bool IsReliable => true;
        // Updates for different players share a packet id and must all arrive.
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(PlayerId);
            packet.Write(Status);
            packet.Write(Sequence);
        }

        public void ReadData(IPacket packet) {
            PlayerId = packet.ReadUShort();
            Status = packet.ReadByte();
            Sequence = packet.ReadUInt();
        }
    }
}
