namespace Sincroniza.Core.Skins;

/// <summary>The catalog the mod works with, and whether the site confirmed it this time.</summary>
public sealed class CatalogState
{
    public CatalogState(SkinCatalog all, bool online)
    {
        All = all;
        Catalog = all.OfKind(CatalogKind.KnightName);
        Huds = all.OfKind(CatalogKind.HudName);
        Online = online;
    }

    /// <summary>Every usable entry, whatever its kind: what is saved and what the cache may keep.</summary>
    public SkinCatalog All { get; }

    /// <summary>The knight skins, which everyone sees on each player.</summary>
    public SkinCatalog Catalog { get; }

    /// <summary>The HUDs, each player's own choice.</summary>
    public SkinCatalog Huds { get; }

    /// <summary>False when the site did not answer: the menu warns of it and offers only skins already downloaded.</summary>
    public bool Online { get; }
}
