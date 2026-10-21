using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Localization
{
    [Collection(LocalizerCollection.Name)]
    public class LocalizationTests : IDisposable
    {
        public void Dispose() => Localizer.Current = Language.English;

        private static Dictionary<string, string> Table(string id)
        {
            using (var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"strings/{id}.json"))
            using (var reader = new StreamReader(stream))
            {
                return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
            }
        }

        [Fact]
        public void Every_language_has_exactly_the_same_keys()
        {
            var english = Table("en").Keys.OrderBy(k => k);

            foreach (var language in Language.Supported)
            {
                Assert.Equal(english, Table(language.Id).Keys.OrderBy(k => k));
            }
        }

        [Fact]
        public void Placeholders_match_between_languages()
        {
            var english = Table("en");
            foreach (var language in Language.Supported)
            {
                foreach (var entry in Table(language.Id))
                {
                    Assert.Equal(Placeholders(english[entry.Key]), Placeholders(entry.Value));
                }
            }
        }

        [Fact]
        public void Messages_render_in_the_language_active_when_displayed()
        {
            var message = new Message("ui.button.installing", 40);

            Localizer.Current = Language.English;
            var english = message.ToString();
            Localizer.Current = Language.PortugueseBrazil;
            var portuguese = message.ToString();

            Assert.Equal("Installing… 40%", english);
            Assert.Equal("Instalando… 40%", portuguese);
        }

        [Fact]
        public void Nested_messages_follow_the_active_language()
        {
            Localizer.Current = Language.PortugueseBrazil;

            Assert.Equal("A versão instalada é desconhecida.",
                new Message("state.e2.installed", new Message("common.unknown")).ToString());
        }

        [Fact]
        public void Unknown_key_falls_back_to_the_key_itself()
        {
            Assert.Equal("no.such.key", Localizer.Get("no.such.key"));
        }

        [Theory]
        [InlineData("pt-BR", "pt-BR")]
        [InlineData("pt-PT", "pt-BR")]
        [InlineData("en-US", "en")]
        [InlineData("ja-JP", "en")]
        public void System_language_maps_to_a_supported_one_with_english_as_fallback(string culture, string expected)
        {
            Assert.Equal(expected, Language.FromCulture(new CultureInfo(culture)).Id);
        }

        [Fact]
        public void Changing_the_language_notifies_listeners()
        {
            var raised = 0;
            Action handler = () => raised++;
            Localizer.Changed += handler;
            try
            {
                Localizer.Current = Language.PortugueseBrazil;
                Localizer.Current = Language.PortugueseBrazil;
            }
            finally
            {
                Localizer.Changed -= handler;
            }

            Assert.Equal(1, raised);
        }

        private static string[] Placeholders(string text) =>
            Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToArray();
    }
}
