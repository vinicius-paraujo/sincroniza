using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Sent by the client right after connecting, carrying its full version. HKMP only sees the major number.
    /// </summary>
    public sealed class HelloPacket : ReliablePacket
    {
        public string Version { get; set; } = string.Empty;

        public override void WriteData(IPacket packet)
        {
            packet.Write(Version);
        }

        public override void ReadData(IPacket packet)
        {
            Version = packet.ReadString(PacketLimits.Version);
        }
    }
}
