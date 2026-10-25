using System.Collections.Generic;
using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    public sealed class FightRosterPacket : IPacketData {
        public string FightId { get; set; } = string.Empty;
        public string Scene { get; set; } = string.Empty;
        public uint Instance { get; set; }
        public uint Sequence { get; set; }
        public ushort InitialCount { get; set; }
        public bool Active { get; set; }
        public bool LocalEligible { get; set; }
        public List<ushort> Eligible { get; set; } = new List<ushort>();
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) {
            packet.Write(FightId); packet.Write(Scene); packet.Write(Instance); packet.Write(Sequence);
            packet.Write(InitialCount); packet.Write(Active); packet.Write(LocalEligible);
            packet.Write((ushort) Eligible.Count);
            foreach (var id in Eligible) packet.Write(id);
        }
        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(64); Scene = packet.ReadString(128); Instance = packet.ReadUInt(); Sequence = packet.ReadUInt();
            InitialCount = packet.ReadUShort(); Active = packet.ReadBool(); LocalEligible = packet.ReadBool();
            Eligible.Clear(); var count = packet.ReadUShort();
            for (var i = 0; i < count; i++) Eligible.Add(packet.ReadUShort());
        }
    }
}
