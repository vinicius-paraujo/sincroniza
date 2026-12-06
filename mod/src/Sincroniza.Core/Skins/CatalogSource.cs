using System;

namespace Sincroniza.Core.Skins;

/// <summary>
/// Brings the catalog up to date with the site. A new catalog is saved and the cache drops what it no longer
/// lists; when the site does not answer, the saved catalog is used and nothing is deleted, since a skin the
/// site merely failed to list is not a withdrawn one.
/// </summary>
public sealed class CatalogSource
{
    private readonly ICatalogTransport _transport;
    private readonly SkinCache _cache;
    private readonly Func<string, SkinCatalog> _parse;

    /// <param name="parse">Reads the catalog's JSON; it may throw on text it cannot read.</param>
    public CatalogSource(ICatalogTransport transport, SkinCache cache, Func<string, SkinCatalog> parse)
    {
        _transport = transport;
        _cache = cache;
        _parse = parse;
    }

    /// <summary>The catalog saved last time, before the site is asked; offline until a refresh confirms it.</summary>
    public CatalogState Saved() => Offline(Read(_cache.LoadCatalog()));

    public CatalogState Refresh()
    {
        SkinCatalog saved = Read(_cache.LoadCatalog());
        // Without a readable saved catalog there is nothing an Unchanged answer could point to.
        CatalogResponse response = _transport.Fetch(saved == null ? null : _cache.LoadTag());
        switch (response.Answer)
        {
            case CatalogAnswer.Changed:
                SkinCatalog fresh = Read(response.Body);
                if (fresh == null) return Offline(saved);
                _cache.SaveCatalog(response.Body, response.ETag);
                return Online(fresh);
            case CatalogAnswer.Unchanged when saved != null:
                return Online(saved);
            default:
                return Offline(saved);
        }
    }

    private CatalogState Online(SkinCatalog catalog)
    {
        _cache.Prune(catalog.Digests());
        return new CatalogState(catalog, true);
    }

    private static CatalogState Offline(SkinCatalog saved) => new CatalogState(saved ?? SkinCatalog.Empty, false);

    private SkinCatalog Read(string json)
    {
        if (json == null) return null;
        try
        {
            return _parse(json)?.Usable();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
