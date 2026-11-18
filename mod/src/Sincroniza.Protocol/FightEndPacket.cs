using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    public sealed class FightEndPacket : ReliablePacket
    {
        public string FightId { get; set; } = string.Empty;
        public uint Instance { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(FightId);
            packet.Write(Instance);
        }

        public override void ReadData(IPacket packet)
        {
            FightId = packet.ReadString(PacketLimits.FightId);
            Instance = packet.ReadUInt();
        }
    }
}
