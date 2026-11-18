using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    // Updates for different players share a packet id and must all arrive.
    public sealed class CombatStatePacket : ReliablePacket
    {
        public ushort PlayerId { get; set; }
        public byte Status { get; set; }
        public uint Sequence { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(PlayerId);
            packet.Write(Status);
            packet.Write(Sequence);
        }

        public override void ReadData(IPacket packet)
        {
            PlayerId = packet.ReadUShort();
            Status = packet.ReadByte();
            Sequence = packet.ReadUInt();
        }
    }
}
