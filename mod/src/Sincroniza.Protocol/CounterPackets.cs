using Hkmp.Networking.Packet;
using Sincroniza.Core.Collection;

namespace Sincroniza.Protocol;

/// <summary>Writes the shared counters in a fixed order.</summary>
internal static class CounterCodec
{
    public static void Write(IPacket packet, CounterValues values)
    {
        foreach (CounterField field in CounterValues.Fields) packet.Write(values[field]);
    }

    public static CounterValues Read(IPacket packet)
    {
        var values = new CounterValues();
        foreach (CounterField field in CounterValues.Fields) values[field] = packet.ReadInt();
        return values;
    }
}

/// <summary>A copy asks the server to apply one change to the shared counters.</summary>
public sealed class CounterRequestPacket : ReliablePacket
{
    /// <summary>Unique for this player, or for the world when <see cref="WorldWide"/>; a repeated request keeps it.</summary>
    public string Id { get; set; }
    /// <summary>
    /// The change belongs to a place of the world, such as a door or a reward, rather than to this player: the same
    /// change asked by two players is applied once and both get the same answer.
    /// </summary>
    public bool WorldWide { get; set; }
    public byte Operation { get; set; }
    public byte Field { get; set; }
    public byte Amount { get; set; } = 1;

    public override void WriteData(IPacket packet)
    {
        packet.Write(Id); packet.Write(WorldWide); packet.Write(Operation); packet.Write(Field); packet.Write(Amount);
    }

    public override void ReadData(IPacket packet)
    {
        Id = packet.ReadString(); WorldWide = packet.ReadBool(); Operation = packet.ReadByte(); Field = packet.ReadByte(); Amount = packet.ReadByte();
    }
}

/// <summary>The server's answer to a counter request: the counters before the gain, or a refusal.</summary>
public sealed class CounterReplyPacket : ReliablePacket
{
    public string Id { get; set; }
    public bool Accepted { get; set; }
    public CounterValues Before { get; set; }
    public uint Version { get; set; }

    public override void WriteData(IPacket packet)
    {
        packet.Write(Id); packet.Write(Accepted); CounterCodec.Write(packet, Before); packet.Write(Version);
    }

    public override void ReadData(IPacket packet)
    {
        Id = packet.ReadString(); Accepted = packet.ReadBool(); Before = CounterCodec.Read(packet); Version = packet.ReadUInt();
    }
}

/// <summary>The shared counters as the server holds them, sent to every copy after each change.</summary>
public sealed class CountersPacket : ReliablePacket
{
    public CounterValues Values { get; set; }
    public uint Version { get; set; }

    public override void WriteData(IPacket packet) { CounterCodec.Write(packet, Values); packet.Write(Version); }
    public override void ReadData(IPacket packet) { Values = CounterCodec.Read(packet); Version = packet.ReadUInt(); }
}
