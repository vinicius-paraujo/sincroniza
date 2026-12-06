using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Skins;

/// <summary>A numbered entry of the skins site catalog, with one to twelve variants.</summary>
public sealed class CatalogSkin
{
    public const string KnightKind = "knight";

    public int Id { get; set; }
    public string Kind { get; set; }
    public Dictionary<string, string> Name { get; set; }
    public CatalogAuthor Author { get; set; }
    public string SourceUrl { get; set; }
    public List<CatalogVariant> Variants { get; set; } = new List<CatalogVariant>();

    public CatalogVariant Variant(int number) => Variants?.FirstOrDefault(variant => variant.Number == number);

    /// <summary>
    /// Whether the mod can offer this entry. Kinds the mod does not know yet are left out, and only an https
    /// source may open from the menu, since any other scheme could start a local program.
    /// </summary>
    public bool IsUsable =>
        Id >= 1 && Id <= ushort.MaxValue
        && Kind == KnightKind
        && CatalogText.HasEnglish(Name)
        && Author != null && !string.IsNullOrWhiteSpace(Author.Name)
        && (SourceUrl == null || IsHttps(SourceUrl))
        && (Author.Url == null || IsHttps(Author.Url))
        && Variants != null && Variants.Count > 0
        && Variants.All(variant => variant.IsValid)
        && Variants.Select(variant => variant.Number).Distinct().Count() == Variants.Count;

    private static bool IsHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && uri.Scheme == Uri.UriSchemeHttps;
}
