using System;
using System.Globalization;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// What a player wears: an entry of the skins site catalog and one of its variants. The game's own knight is
/// skin 0, variant 0; every catalog entry numbers its variants from 1.
/// </summary>
public readonly struct SkinChoice : IEquatable<SkinChoice>
{
    public const byte MaxVariant = 12;

    public static readonly SkinChoice Default = new SkinChoice(0, 0);

    public SkinChoice(ushort skin, byte variant)
    {
        Skin = skin;
        Variant = variant;
    }

    public ushort Skin { get; }
    public byte Variant { get; }

    public bool IsDefault => Skin == 0;

    /// <summary>Whether a choice received from another copy names something that can exist.</summary>
    public bool IsValid => IsDefault ? Variant == 0 : Variant >= 1 && Variant <= MaxVariant;

    public bool Equals(SkinChoice other) => Skin == other.Skin && Variant == other.Variant;
    public override bool Equals(object obj) => obj is SkinChoice other && Equals(other);
    public override int GetHashCode() => (Skin << 8) | Variant;
    public static bool operator ==(SkinChoice left, SkinChoice right) => left.Equals(right);
    public static bool operator !=(SkinChoice left, SkinChoice right) => !left.Equals(right);

    /// <summary>
    /// Reads "3/2" as skin 3, variant 2, and a bare "3" as variant 1 of skin 3; "0" is the game's knight.
    /// </summary>
    public static bool TryParse(string text, out SkinChoice choice)
    {
        choice = Default;
        if (string.IsNullOrEmpty(text)) return false;
        string[] parts = text.Split('/');
        if (parts.Length > 2 || !ushort.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out ushort skin)) return false;
        byte variant = (byte)(skin == 0 ? 0 : 1);
        if (parts.Length == 2 && !byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out variant)) return false;
        var parsed = new SkinChoice(skin, variant);
        if (!parsed.IsValid) return false;
        choice = parsed;
        return true;
    }

    /// <summary>"3/2" for skin 3, variant 2, as the logs and the site's audit write it.</summary>
    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}/{1}", Skin, Variant);
}
