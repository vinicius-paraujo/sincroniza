using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    public sealed class VisualChoicePacket : IPacketData {
        public byte Visual { get; set; }
        public uint Sequence { get; set; }
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) { packet.Write(Visual); packet.Write(Sequence); }
        public void ReadData(IPacket packet) { Visual = packet.ReadByte(); Sequence = packet.ReadUInt(); }
    }

    public sealed class VisualStatePacket : IPacketData {
        public ushort Player { get; set; }
        public byte Visual { get; set; }
        public uint Sequence { get; set; }
        public bool IsReliable => true;
        // A lost collection must still be resent even when another player's choice is queued.
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) { packet.Write(Player); packet.Write(Visual); packet.Write(Sequence); }
        public void ReadData(IPacket packet) { Player = packet.ReadUShort(); Visual = packet.ReadByte(); Sequence = packet.ReadUInt(); }
    }
}
