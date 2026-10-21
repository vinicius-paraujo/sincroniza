using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Sent by the server when every player is waiting: each client releases the fight it was holding.
    /// </summary>
    public sealed class BarrierReleasePacket : IPacketData {
        private const int MaxIdLength = 64;

        public string FightId { get; set; } = string.Empty;

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) => packet.Write(FightId);

        public void ReadData(IPacket packet) => FightId = packet.ReadString(MaxIdLength);
    }
}
