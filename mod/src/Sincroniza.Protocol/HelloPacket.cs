using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Sent by the client right after connecting, carrying its full version. HKMP only sees the major number.
    /// </summary>
    public sealed class HelloPacket : IPacketData {
        private const int MaxVersionLength = 32;

        public string Version { get; set; } = string.Empty;

        public bool IsReliable => true;

        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Version);
        }

        public void ReadData(IPacket packet) {
            Version = packet.ReadString(MaxVersionLength);
        }
    }
}
