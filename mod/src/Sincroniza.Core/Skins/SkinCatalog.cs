using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>The skins site catalog: every published entry, at the revision the site gave.</summary>
public sealed class SkinCatalog
{
    public long Revision { get; set; }
    public List<CatalogSkin> Skins { get; set; } = new List<CatalogSkin>();

    public static readonly SkinCatalog Empty = new SkinCatalog();

    /// <summary>The same catalog without the entries the mod cannot use, ordered by number.</summary>
    public SkinCatalog Usable() => new SkinCatalog
    {
        Revision = Revision,
        Skins = (Skins ?? new List<CatalogSkin>()).Where(skin => skin != null && skin.IsUsable)
            .GroupBy(skin => skin.Id).Where(same => same.Count() == 1).Select(same => same.Single())
            .OrderBy(skin => skin.Id).ToList(),
    };

    /// <summary>Only the entries of one kind, which number their choices on their own.</summary>
    public SkinCatalog OfKind(string kind) => new SkinCatalog
    {
        Revision = Revision,
        Skins = Skins.Where(skin => skin.Kind == kind).ToList(),
    };

    public CatalogSkin Skin(int id) => Skins.FirstOrDefault(skin => skin.Id == id);

    /// <summary>The variant a choice names, or null for the game's knight and for what the catalog lacks.</summary>
    public CatalogVariant Find(SkinChoice choice) => choice.IsDefault ? null : Skin(choice.Skin)?.Variant(choice.Variant);

    public bool Lists(SkinChoice choice) => choice.IsDefault || Find(choice) != null;

    /// <summary>The digest of every file the catalog lists: what the cache may keep.</summary>
    public ISet<string> Digests() => new HashSet<string>(
        Skins.SelectMany(skin => skin.Variants).SelectMany(variant => variant.Files).Select(file => file.Sha256));
}
