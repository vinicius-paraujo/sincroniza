using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// A packet that always arrives, and is never dropped because a newer one of the same id is queued. Most packets
    /// carry a distinct event, such as one player's update or one purchase, so a newer packet does not replace an
    /// older one. Packets that only carry the latest state implement <see cref="IPacketData"/> directly.
    /// </summary>
    public abstract class ReliablePacket : IPacketData
    {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public abstract void WriteData(IPacket packet);
        public abstract void ReadData(IPacket packet);
    }
}
