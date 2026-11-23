using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Localization;

/// <summary>
/// Checks the client's shipped text files, so a missing translation is caught before release.
/// </summary>
public class TextFileTests
{
    private static readonly Regex Placeholder = new Regex(@"\{\d+\}");

    private static Dictionary<string, string> Load(string languageCode)
    {
        // The base directory, not the assembly location, because xUnit runs a shadow copy.
        string path = Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "Strings", languageCode + ".json");
        return JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path));
    }

    public static IEnumerable<object[]> Languages()
    {
        yield return new object[] { LanguageCode.English };
        yield return new object[] { LanguageCode.BrazilianPortuguese };
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_language_has_exactly_the_english_keys(string languageCode)
    {
        IOrderedEnumerable<string> english = Load(LanguageCode.English).Keys.OrderBy(k => k);
        IOrderedEnumerable<string> other = Load(languageCode).Keys.OrderBy(k => k);
        Assert.Equal(english, other);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_text_keeps_the_english_placeholders(string languageCode)
    {
        Dictionary<string, string> english = Load(LanguageCode.English);
        foreach (KeyValuePair<string, string> pair in Load(languageCode))
        {
            IOrderedEnumerable<string> expected = Placeholder.Matches(english[pair.Key]).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
            IOrderedEnumerable<string> actual = Placeholder.Matches(pair.Value).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
            Assert.Equal(expected, actual);
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_visual_has_a_name_and_description(string languageCode)
    {
        Dictionary<string, string> texts = Load(languageCode);
        foreach (byte id in VisualCatalog.Bundled)
        {
            Assert.True(texts.ContainsKey("visuals." + VisualCatalog.Key(id) + ".name"));
            Assert.True(texts.ContainsKey("visuals." + VisualCatalog.Key(id) + ".description"));
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void No_text_is_empty(string languageCode)
    {
        Assert.DoesNotContain(Load(languageCode), pair => string.IsNullOrWhiteSpace(pair.Value));
    }
}
