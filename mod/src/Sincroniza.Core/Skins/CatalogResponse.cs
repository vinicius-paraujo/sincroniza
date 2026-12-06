namespace Sincroniza.Core.Skins;

/// <summary>What the skins site answered to a catalog request.</summary>
public sealed class CatalogResponse
{
    private CatalogResponse(CatalogAnswer answer, string body, string etag)
    {
        Answer = answer;
        Body = body;
        ETag = etag;
    }

    public CatalogAnswer Answer { get; }
    public string Body { get; }
    public string ETag { get; }

    public static CatalogResponse Changed(string body, string etag) => new CatalogResponse(CatalogAnswer.Changed, body, etag);
    public static readonly CatalogResponse Unchanged = new CatalogResponse(CatalogAnswer.Unchanged, null, null);
    public static readonly CatalogResponse Unreachable = new CatalogResponse(CatalogAnswer.Unreachable, null, null);
}

public enum CatalogAnswer
{
    Changed,
    Unchanged,
    Unreachable,
}
