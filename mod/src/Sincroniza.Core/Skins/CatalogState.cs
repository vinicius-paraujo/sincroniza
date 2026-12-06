namespace Sincroniza.Core.Skins;

/// <summary>The catalog the mod works with, and whether the site confirmed it this time.</summary>
public sealed class CatalogState
{
    public CatalogState(SkinCatalog catalog, bool online)
    {
        Catalog = catalog;
        Online = online;
    }

    public SkinCatalog Catalog { get; }

    /// <summary>False when the site did not answer: the menu warns of it and offers only skins already downloaded.</summary>
    public bool Online { get; }
}
