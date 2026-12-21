using Hkmp.Networking.Packet;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Protocol;

// The HUD travels with the skin: nobody sees it on the player, but the waiting band draws each player's mask from it.
public sealed class VisualChoicePacket : ReliablePacket
{
    public SkinChoice Visual { get; set; }
    public SkinChoice Hud { get; set; }
    public uint Sequence { get; set; }
    public override void WriteData(IPacket packet) { SkinChoiceCodec.Write(packet, Visual); SkinChoiceCodec.Write(packet, Hud); packet.Write(Sequence); }
    public override void ReadData(IPacket packet) { Visual = SkinChoiceCodec.Read(packet); Hud = SkinChoiceCodec.Read(packet); Sequence = packet.ReadUInt(); }
}

// A lost collection must still be resent even when another player's choice is queued.
public sealed class VisualStatePacket : ReliablePacket
{
    public ushort Player { get; set; }
    public SkinChoice Visual { get; set; }
    public SkinChoice Hud { get; set; }
    public uint Sequence { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Player); SkinChoiceCodec.Write(packet, Visual); SkinChoiceCodec.Write(packet, Hud); packet.Write(Sequence); }
    public override void ReadData(IPacket packet) { Player = packet.ReadUShort(); Visual = SkinChoiceCodec.Read(packet); Hud = SkinChoiceCodec.Read(packet); Sequence = packet.ReadUInt(); }
}

// Asks the server for one player's choice; several players can be asked in the same tick, hence a collection.
public sealed class VisualStateRequestPacket : ReliablePacket
{
    public ushort Player { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Player); }
    public override void ReadData(IPacket packet) { Player = packet.ReadUShort(); }
}

/// <summary>A skin choice on the wire: the skin number in two bytes, then the variant in one.</summary>
internal static class SkinChoiceCodec
{
    public static void Write(IPacket packet, SkinChoice choice) { packet.Write(choice.Skin); packet.Write(choice.Variant); }

    // A choice that names nothing that can exist is read as the game's knight, so a broken copy cannot break the others.
    public static SkinChoice Read(IPacket packet)
    {
        var choice = new SkinChoice(packet.ReadUShort(), packet.ReadByte());
        return choice.IsValid ? choice : SkinChoice.Default;
    }
}
