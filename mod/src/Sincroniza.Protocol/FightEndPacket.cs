using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    public sealed class FightEndPacket : IPacketData {
        public string FightId { get; set; } = string.Empty;
        public uint Instance { get; set; }
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(FightId);
            packet.Write(Instance);
        }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(64);
            Instance = packet.ReadUInt();
        }
    }
}
