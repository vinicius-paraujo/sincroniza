using Hkmp.Networking.Packet;
using Sincroniza.Core.Collection;

namespace Sincroniza.Protocol;

/// <summary>Names one item source: an object in a room. Used to ask for it and to announce it was taken.</summary>
public sealed class SourcePacket : ReliablePacket
{
    /// <summary>Sent as <see cref="Gain"/> by sources whose pickup changes no shared counter.</summary>
    public const byte NoGain = byte.MaxValue;

    public string Scene { get; set; }
    public string Id { get; set; }

    /// <summary>The counter gain the pickup brings, applied by the server together with the grant.</summary>
    public byte Gain { get; set; } = NoGain;

    public override void WriteData(IPacket packet) { packet.Write(Scene); packet.Write(Id); packet.Write(Gain); }
    public override void ReadData(IPacket packet) { Scene = packet.ReadString(); Id = packet.ReadString(); Gain = packet.ReadByte(); }
}

/// <summary>The server's answer to the copy that asked for a source.</summary>
public sealed class SourceReplyPacket : ReliablePacket
{
    public string Scene { get; set; }
    public string Id { get; set; }
    public bool Granted { get; set; }

    /// <summary>For a granted source with a gain: the counters before it, and their version after it.</summary>
    public CounterValues Before { get; set; }
    public uint Version { get; set; }

    public override void WriteData(IPacket packet)
    {
        packet.Write(Scene); packet.Write(Id); packet.Write(Granted);
        packet.Write(Before != null);
        if (Before != null) { CounterCodec.Write(packet, Before); packet.Write(Version); }
    }

    public override void ReadData(IPacket packet)
    {
        Scene = packet.ReadString(); Id = packet.ReadString(); Granted = packet.ReadBool();
        if (packet.ReadBool()) { Before = CounterCodec.Read(packet); Version = packet.ReadUInt(); }
    }
}
