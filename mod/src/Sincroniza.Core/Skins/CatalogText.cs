using System.Collections.Generic;

namespace Sincroniza.Core.Skins;

/// <summary>Reads a name the site gives in several languages, falling back to English.</summary>
public static class CatalogText
{
    public const string FallbackLanguage = "en";

    public static bool HasEnglish(Dictionary<string, string> names) =>
        names != null && names.TryGetValue(FallbackLanguage, out string english) && !string.IsNullOrWhiteSpace(english);

    public static string In(Dictionary<string, string> names, string language)
    {
        if (names == null) return null;
        if (language != null && names.TryGetValue(language, out string name) && !string.IsNullOrWhiteSpace(name)) return name;
        return names.TryGetValue(FallbackLanguage, out string english) ? english : null;
    }
}
