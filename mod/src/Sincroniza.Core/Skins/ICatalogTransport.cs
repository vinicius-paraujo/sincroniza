namespace Sincroniza.Core.Skins;

/// <summary>Asks the skins site for its catalog.</summary>
public interface ICatalogTransport
{
    /// <param name="etag">The tag of the catalog already saved, or null; the site answers Unchanged when it still matches.</param>
    CatalogResponse Fetch(string etag);
}
