using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// A player took the false spell the Soul Master leaves after its first form. Sent by that player's client to
    /// the server, and by the server to everyone else in the room, so the whole group falls with the broken floor.
    /// </summary>
    public sealed class FalseSpellPacket : IPacketData {
        /// <summary>The player who took it; set by the server.</summary>
        public ushort Player { get; set; }
        public string Scene { get; set; } = "";

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Player); packet.Write(Scene);
        }

        public void ReadData(IPacket packet) {
            Player = packet.ReadUShort(); Scene = packet.ReadString();
        }
    }
}
