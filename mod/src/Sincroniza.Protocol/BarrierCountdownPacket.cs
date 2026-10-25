using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Sent by the server when everyone is waiting at a fight, and again with zero seconds when someone
    /// leaves or joins before it ends. The release that follows the countdown is a separate packet.
    /// </summary>
    public sealed class BarrierCountdownPacket : IPacketData {
        private const int MaxIdLength = 64;

        public string FightId { get; set; } = string.Empty;
        /// <summary>How long until the release; zero cancels the countdown.</summary>
        public float Seconds { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(FightId);
            packet.Write(Seconds);
        }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(MaxIdLength);
            Seconds = packet.ReadFloat();
        }
    }
}
