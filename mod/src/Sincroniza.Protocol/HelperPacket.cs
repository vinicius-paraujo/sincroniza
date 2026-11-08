using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// A change in a player's Helper, the bug that carries a knight that gave up a wait onto its way out. Sent by
    /// that player's client to the server, and by the server to everyone else with the player filled in. A carry
    /// is fully described by its points, so each change is sent once and every game plays it on its own.
    /// </summary>
    public sealed class HelperPacket : IPacketData {
        /// <summary>The player whose knight is carried; set by the server.</summary>
        public ushort Player { get; set; }
        public string Scene { get; set; } = "";

        /// <summary>0 for a carry, 1 for flying away.</summary>
        public byte Kind { get; set; }
        public float FromX { get; set; }
        public float FromY { get; set; }
        public float ToX { get; set; }
        public float ToY { get; set; }
        public float StartX { get; set; }
        public float StartY { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Player); packet.Write(Scene); packet.Write(Kind);
            packet.Write(FromX); packet.Write(FromY); packet.Write(ToX); packet.Write(ToY); packet.Write(StartX); packet.Write(StartY);
        }

        public void ReadData(IPacket packet) {
            Player = packet.ReadUShort(); Scene = packet.ReadString(); Kind = packet.ReadByte();
            FromX = packet.ReadFloat(); FromY = packet.ReadFloat(); ToX = packet.ReadFloat(); ToY = packet.ReadFloat();
            StartX = packet.ReadFloat(); StartY = packet.ReadFloat();
        }
    }
}
