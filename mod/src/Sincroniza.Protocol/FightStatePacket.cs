using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    public sealed class FightStatePacket : ReliablePacket
    {
        public string FightId { get; set; } = string.Empty;
        public string Scene { get; set; } = string.Empty;
        public uint Instance { get; set; }
        public uint Sequence { get; set; }
        public bool Active { get; set; }
        public bool Victory { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(FightId);
            packet.Write(Scene);
            packet.Write(Instance);
            packet.Write(Sequence);
            packet.Write(Active);
            packet.Write(Victory);
        }

        public override void ReadData(IPacket packet)
        {
            FightId = packet.ReadString(PacketLimits.FightId);
            Scene = packet.ReadString(PacketLimits.Scene);
            Instance = packet.ReadUInt();
            Sequence = packet.ReadUInt();
            Active = packet.ReadBool();
            Victory = packet.ReadBool();
        }
    }
}
