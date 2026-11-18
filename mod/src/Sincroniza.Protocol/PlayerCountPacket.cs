using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Sent by the server whenever N changes, and to each client once it says hello.
    /// </summary>
    public sealed class PlayerCountPacket : IPacketData
    {
        public ushort Count { get; set; }

        /// <summary>Grows with every announcement, so a client can ignore one that arrives late.</summary>
        public uint Sequence { get; set; }

        public bool IsReliable => true;

        // Only the latest count matters, so an older one still in flight can be dropped.
        public bool DropReliableDataIfNewerExists => true;

        public void WriteData(IPacket packet)
        {
            packet.Write(Count);
            packet.Write(Sequence);
        }

        public void ReadData(IPacket packet)
        {
            Count = packet.ReadUShort();
            Sequence = packet.ReadUInt();
        }
    }
}
