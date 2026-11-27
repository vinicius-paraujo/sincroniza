using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol;

public sealed class VisualChoicePacket : ReliablePacket
{
    public byte Visual { get; set; }
    public uint Sequence { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Visual); packet.Write(Sequence); }
    public override void ReadData(IPacket packet) { Visual = packet.ReadByte(); Sequence = packet.ReadUInt(); }
}

// A lost collection must still be resent even when another player's choice is queued.
public sealed class VisualStatePacket : ReliablePacket
{
    public ushort Player { get; set; }
    public byte Visual { get; set; }
    public uint Sequence { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Player); packet.Write(Visual); packet.Write(Sequence); }
    public override void ReadData(IPacket packet) { Player = packet.ReadUShort(); Visual = packet.ReadByte(); Sequence = packet.ReadUInt(); }
}

// Asks the server for one player's choice; several players can be asked in the same tick, hence a collection.
public sealed class VisualStateRequestPacket : ReliablePacket
{
    public ushort Player { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Player); }
    public override void ReadData(IPacket packet) { Player = packet.ReadUShort(); }
}
