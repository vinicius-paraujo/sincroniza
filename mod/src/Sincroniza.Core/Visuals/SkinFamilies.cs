using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// Groups the skin pack for the menu: each family becomes one entry holding its variants, and a skin without a
/// family is an entry of its own. Every variant keeps its own id, so the network never sees the grouping.
/// </summary>
public static class SkinFamilies
{
    /// <param name="skins">Pack skins in id order, with their manifests.</param>
    /// <returns>Entries in the order of their first skin; variants keep the id order.</returns>
    public static IReadOnlyList<IReadOnlyList<byte>> Group(IEnumerable<KeyValuePair<byte, SkinManifest>> skins)
    {
        var entries = new List<List<byte>>();
        var families = new Dictionary<string, List<byte>>(StringComparer.Ordinal);
        foreach (KeyValuePair<byte, SkinManifest> skin in skins)
        {
            string family = skin.Value.Family;
            if (family != null && families.TryGetValue(family, out List<byte> entry)) { entry.Add(skin.Key); continue; }
            entry = new List<byte> { skin.Key };
            entries.Add(entry);
            if (family != null) families[family] = entry;
        }
        return entries.Select(entry => (IReadOnlyList<byte>)entry.AsReadOnly()).ToList().AsReadOnly();
    }

    /// <summary>The variant one step away, wrapping around the family.</summary>
    public static byte Step(IReadOnlyList<byte> entry, byte current, int direction)
    {
        int index = Math.Max(0, IndexOf(entry, current));
        return entry[((index + direction) % entry.Count + entry.Count) % entry.Count];
    }

    public static int IndexOf(IReadOnlyList<byte> entry, byte id)
    {
        for (int i = 0; i < entry.Count; i++) if (entry[i] == id) return i;
        return -1;
    }
}
