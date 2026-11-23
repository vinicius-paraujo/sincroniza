using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// The description of a skin from the skin pack, read from the skin.json next to its sheets. Community skins
/// always carry their author and where the author published them, so the menu can credit both.
/// </summary>
public sealed class SkinManifest
{
    public const string FallbackLanguage = "en";
    private const int MaxText = 64;

    public int Id { get; set; }
    public Dictionary<string, string> Name { get; set; } = new Dictionary<string, string>();
    public string Author { get; set; }
    public string Source { get; set; }
    public string Via { get; set; }
    // Skins of one family are versions of the same artwork; the menu lists them once and picks the version.
    public string Family { get; set; }
    public Dictionary<string, string> FamilyName { get; set; }
    public Dictionary<string, string> Variant { get; set; }

    public string NameIn(string language) => In(Name, language);
    public string FamilyNameIn(string language) => Family == null ? NameIn(language) : In(FamilyName, language);
    public string VariantIn(string language) => Family == null ? null : In(Variant, language);

    /// <returns>Why the manifest cannot be used, or null when it can.</returns>
    public string Problem()
    {
        if (Id < VisualCatalog.FirstPackId || Id > byte.MaxValue) return $"id must be between {VisualCatalog.FirstPackId} and {byte.MaxValue}";
        if (Name == null || !Name.TryGetValue(FallbackLanguage, out string english) || Blank(english)) return "an English name is required";
        foreach (string name in Name.Values) if (Blank(name)) return "names must be short and not empty";
        if (Blank(Author)) return "the author is required";
        // Only a web page may open from the menu; any other scheme could start a local program.
        if (!Uri.TryCreate(Source, UriKind.Absolute, out Uri source) || source.Scheme != Uri.UriSchemeHttps) return "the source must be an https link";
        if (Via != null && Blank(Via)) return "via must be short and not empty when present";
        if (Family != null)
        {
            if (!FamilyKey.IsMatch(Family)) return "family must be lowercase letters, digits and hyphens";
            if (!Named(FamilyName)) return "a family needs an English family name";
            if (!Named(Variant)) return "a family needs an English variant name";
        }
        else if (FamilyName != null || Variant != null) return "a variant needs a family";
        return null;
    }

    public bool PublishedOnDiscord =>
        Uri.TryCreate(Source, UriKind.Absolute, out Uri source)
        && (source.Host == "discord.com" || source.Host == "discordapp.com" || source.Host.EndsWith(".discord.com", StringComparison.Ordinal));

    private static readonly Regex FamilyKey = new Regex("^[a-z0-9][a-z0-9-]{0,47}$");

    private static string In(Dictionary<string, string> names, string language) =>
        language != null && names.TryGetValue(language, out string name) && !string.IsNullOrWhiteSpace(name) ? name : names[FallbackLanguage];

    private static bool Named(Dictionary<string, string> names) =>
        names != null && names.TryGetValue(FallbackLanguage, out string english) && !Blank(english) && !names.Values.Any(Blank);

    private static bool Blank(string text) => string.IsNullOrWhiteSpace(text) || text.Length > MaxText;
}
