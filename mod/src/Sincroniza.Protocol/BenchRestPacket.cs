using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// A player rested at a bench. Sent by that player's client to the server, and by the server to everyone else,
    /// so the room objects that a rest brings back return for the whole group.
    /// </summary>
    public sealed class BenchRestPacket : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        // The packet carries no data; arriving is the whole message.
        public void WriteData(IPacket packet) => packet.Write(true);

        public void ReadData(IPacket packet) => packet.ReadBool();
    }
}
