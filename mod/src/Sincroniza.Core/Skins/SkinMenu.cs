using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>What the visuals menu lists, and which previews it fetches ahead of the player.</summary>
public static class SkinMenu
{
    /// <summary>How many rows on each side of the focused one have their previews fetched ahead.</summary>
    public const int Reach = 2;

    /// <summary>
    /// The game's knight first, then the catalog's entries by name in the player's language. Without the site
    /// only what is already downloaded can be chosen, so entries and variants that are not are left out.
    /// </summary>
    public static IReadOnlyList<SkinMenuEntry> Entries(SkinCatalog catalog, bool online, Func<SkinChoice, bool> downloaded, string language = null)
    {
        var entries = new List<SkinMenuEntry> { new SkinMenuEntry(0, new byte[] { 0 }) };
        // Catalog numbers follow publication, so families and late additions would land out of place.
        IEnumerable<CatalogSkin> byName = catalog.Skins
            .OrderBy(skin => CatalogText.In(skin.Name, language) ?? string.Empty, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(skin => skin.Id);
        foreach (CatalogSkin skin in byName)
        {
            byte[] variants = skin.Variants.OrderBy(variant => variant.Number).Select(variant => (byte)variant.Number)
                .Where(number => online || downloaded(new SkinChoice((ushort)skin.Id, number))).ToArray();
            if (variants.Length > 0) entries.Add(new SkinMenuEntry((ushort)skin.Id, variants));
        }
        return entries;
    }

    public static int RowOf(IReadOnlyList<SkinMenuEntry> entries, SkinChoice choice)
    {
        for (int i = 0; i < entries.Count; i++) if (entries[i].Holds(choice)) return i;
        return -1;
    }

    /// <summary>
    /// The previews to fetch after the focused one: the other variants of its family, then the first variant of
    /// the rows around it, nearest first. The game's knight has its preview built in.
    /// </summary>
    public static IReadOnlyList<SkinChoice> Around(IReadOnlyList<SkinMenuEntry> entries, SkinChoice focused)
    {
        var around = new List<SkinChoice>();
        int row = RowOf(entries, focused);
        if (row < 0) return around;
        around.AddRange(entries[row].Variants.Select(variant => new SkinChoice(entries[row].Skin, variant)).Where(choice => choice != focused));
        for (int distance = 1; distance <= Reach; distance++)
            foreach (int other in new[] { row - distance, row + distance })
                if (other >= 0 && other < entries.Count) around.Add(entries[other].First);
        return around.Where(choice => !choice.IsDefault).Distinct().ToList();
    }

    /// <summary>
    /// Whether a choice must go back to the game's knight: only when the site answered and no longer lists it,
    /// since without an answer a missing skin may simply not have been confirmed.
    /// </summary>
    public static bool Withdrawn(SkinChoice choice, CatalogState state) => state.Online && !state.Catalog.Lists(choice);
}
