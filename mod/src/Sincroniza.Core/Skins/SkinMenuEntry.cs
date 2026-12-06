using System.Collections.Generic;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>One row of the visuals menu: a catalog number and the variants the arrows step through.</summary>
public sealed class SkinMenuEntry
{
    public SkinMenuEntry(ushort skin, IReadOnlyList<byte> variants)
    {
        Skin = skin;
        Variants = variants;
    }

    public ushort Skin { get; }
    public IReadOnlyList<byte> Variants { get; }
    public bool IsFamily => Variants.Count > 1;
    public bool Holds(SkinChoice choice) => choice.Skin == Skin && IndexOf(choice) >= 0;
    public SkinChoice First => new SkinChoice(Skin, Variants[0]);

    public int IndexOf(SkinChoice choice)
    {
        if (choice.Skin != Skin) return -1;
        for (int i = 0; i < Variants.Count; i++) if (Variants[i] == choice.Variant) return i;
        return -1;
    }

    /// <summary>The next or previous variant, wrapping around the family.</summary>
    public SkinChoice Step(SkinChoice current, int direction)
    {
        int index = IndexOf(current);
        int next = ((index < 0 ? 0 : index) + direction) % Variants.Count;
        return new SkinChoice(Skin, Variants[next < 0 ? next + Variants.Count : next]);
    }
}
