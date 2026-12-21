using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Sincroniza.Core.Skins;

namespace Sincroniza.Core.Tests.Skins;

internal static class CatalogSamples
{
    public static string Digest(string content)
    {
        using (var sha = SHA256.Create())
            return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(content)).Select(b => b.ToString("x2")).ToArray());
    }

    public static CatalogFile File(string name, string content) =>
        new CatalogFile { Name = name, Bytes = content.Length, Width = 1, Height = 1, Sha256 = Digest(content) };

    public static CatalogVariant Variant(int number, string seed) => new CatalogVariant
    {
        Number = number,
        Files = new List<CatalogFile>
        {
            File(CatalogFile.Knight, seed + "k"),
            File(CatalogFile.Sprint, seed + "s"),
            File(CatalogFile.Preview, seed + "p"),
        },
    };

    public static CatalogSkin Skin(int id, params CatalogVariant[] variants) => new CatalogSkin
    {
        Id = id,
        Kind = CatalogKind.KnightName,
        Name = new Dictionary<string, string> { ["en"] = "Skin " + id },
        Author = new CatalogAuthor { Name = "someone" },
        Variants = variants.ToList(),
    };

    public static CatalogVariant HudVariant(int number, string seed, bool hud = true, bool orb = true)
    {
        var files = new List<CatalogFile> { File(CatalogFile.Preview, seed + "p") };
        if (hud) files.Add(File(CatalogFile.Hud, seed + "h"));
        if (orb) files.Add(File(CatalogFile.OrbFull, seed + "o"));
        return new CatalogVariant { Number = number, Files = files };
    }

    public static CatalogSkin HudSkin(int id, params CatalogVariant[] variants)
    {
        CatalogSkin skin = Skin(id, variants);
        skin.Kind = CatalogKind.HudName;
        return skin;
    }

    public static SkinCatalog Catalog(params CatalogSkin[] skins) => new SkinCatalog { Revision = 1, Skins = skins.ToList() };

    public static string Json(SkinCatalog catalog) => JsonConvert.SerializeObject(catalog);

    public static SkinCatalog Parse(string json) => JsonConvert.DeserializeObject<SkinCatalog>(json);
}
