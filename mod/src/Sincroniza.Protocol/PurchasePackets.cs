using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol;

/// <summary>A copy asks to buy an item a shop sells once for the whole world, before anything is paid.</summary>
public sealed class PurchasePacket : ReliablePacket
{
    public string Scene { get; set; }
    /// <summary>The game's save field that marks the item as bought.</summary>
    public string Item { get; set; }

    public override void WriteData(IPacket packet) { packet.Write(Scene); packet.Write(Item); }
    public override void ReadData(IPacket packet) { Scene = packet.ReadString(); Item = packet.ReadString(); }
}

/// <summary>Whether the purchase may go on; only the first copy to ask buys the item.</summary>
public sealed class PurchaseReplyPacket : ReliablePacket
{
    public string Scene { get; set; }
    public string Item { get; set; }
    public bool Granted { get; set; }

    public override void WriteData(IPacket packet) { packet.Write(Scene); packet.Write(Item); packet.Write(Granted); }
    public override void ReadData(IPacket packet) { Scene = packet.ReadString(); Item = packet.ReadString(); Granted = packet.ReadBool(); }
}
