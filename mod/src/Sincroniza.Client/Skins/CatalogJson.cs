using Newtonsoft.Json;
using Sincroniza.Core.Skins;

namespace Sincroniza.Client.Skins;

/// <summary>Reads the catalog the site sends; fields the mod does not know are ignored.</summary>
internal static class CatalogJson
{
    private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Ignore,
        MaxDepth = 16,
    };

    public static SkinCatalog Parse(string json) => JsonConvert.DeserializeObject<SkinCatalog>(json, Settings);
}
