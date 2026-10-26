using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    public enum FlightTrigger : byte { None, Mark, Exception, Divergence }
    public sealed class FlightReportPacket : IPacketData {
        public string Session { get; set; } = "";
        public string Scene { get; set; } = "";
        public double LocalTime { get; set; }
        public bool IsHost { get; set; }
        public FlightTrigger Trigger { get; set; }
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket p) { p.Write(Session); p.Write(Scene); p.Write(LocalTime); p.Write(IsHost); p.Write((byte) Trigger); }
        public void ReadData(IPacket p) { Session = p.ReadString(36); Scene = p.ReadString(100); LocalTime = p.ReadDouble(); IsHost = p.ReadBool(); Trigger = (FlightTrigger) p.ReadByte(); }
    }
    public sealed class FlightClockPacket : IPacketData {
        public string Session { get; set; } = "";
        public ushort Player { get; set; }
        public double Echo { get; set; }
        public double ServerTime { get; set; }
        public bool IsReliable => false;
        public bool DropReliableDataIfNewerExists => true;
        public void WriteData(IPacket p) { p.Write(Session); p.Write(Player); p.Write(Echo); p.Write(ServerTime); }
        public void ReadData(IPacket p) { Session = p.ReadString(36); Player = p.ReadUShort(); Echo = p.ReadDouble(); ServerTime = p.ReadDouble(); }
    }
    public sealed class FlightCapturePacket : IPacketData {
        public string Session { get; set; } = "";
        public string Incident { get; set; } = "";
        public string Scene { get; set; } = "";
        public ushort Initiator { get; set; }
        public double ServerTime { get; set; }
        public FlightTrigger Trigger { get; set; }
        public ushort[] Players { get; set; } = new ushort[0];
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket p) {
            p.Write(Session); p.Write(Incident); p.Write(Scene); p.Write(Initiator); p.Write(ServerTime); p.Write((byte) Trigger);
            p.Write((ushort) Players.Length); foreach (var id in Players) p.Write(id);
        }
        public void ReadData(IPacket p) {
            Session = p.ReadString(36); Incident = p.ReadString(36); Scene = p.ReadString(100); Initiator = p.ReadUShort();
            ServerTime = p.ReadDouble(); Trigger = (FlightTrigger) p.ReadByte();
            var count = p.ReadUShort();
            if (count > 256) throw new System.FormatException("Invalid capture roster.");
            Players = new ushort[count]; for (var i = 0; i < count; i++) Players[i] = p.ReadUShort();
        }
    }
}
