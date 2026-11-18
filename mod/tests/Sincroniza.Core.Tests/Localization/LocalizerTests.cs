using System.Collections.Generic;
using Sincroniza.Core.Localization;
using Xunit;

namespace Sincroniza.Core.Tests.Localization
{
    public class LocalizerTests
    {
        private static TextCatalog Catalog()
        {
            var catalog = new TextCatalog();
            catalog.Add(LanguageCode.English, new Dictionary<string, string>
            {
                ["greeting"] = "Hello, {0}",
                ["only.english"] = "English only",
            });
            catalog.Add(LanguageCode.BrazilianPortuguese, new Dictionary<string, string>
            {
                ["greeting"] = "Olá, {0}",
            });
            return catalog;
        }

        [Fact]
        public void Uses_the_active_language()
        {
            var texts = new Localizer(Catalog(), () => LanguageCode.BrazilianPortuguese);
            Assert.Equal("Olá, Markineo", texts.Get("greeting", "Markineo"));
        }

        [Fact]
        public void Falls_back_to_english_for_a_missing_key()
        {
            var texts = new Localizer(Catalog(), () => LanguageCode.BrazilianPortuguese);
            Assert.Equal("English only", texts.Get("only.english"));
        }

        [Fact]
        public void Falls_back_to_english_for_an_unknown_language()
        {
            var texts = new Localizer(Catalog(), () => "xx");
            Assert.Equal("Hello, Lia", texts.Get("greeting", "Lia"));
        }

        [Fact]
        public void Returns_the_key_when_no_language_has_it()
        {
            var texts = new Localizer(Catalog(), () => LanguageCode.English);
            Assert.Equal("missing.key", texts.Get("missing.key"));
        }

        [Fact]
        public void Follows_a_language_change_without_rebuilding()
        {
            var language = LanguageCode.English;
            var texts = new Localizer(Catalog(), () => language);
            Assert.Equal("Hello, Tomé", texts.Get("greeting", "Tomé"));

            language = LanguageCode.BrazilianPortuguese;
            Assert.Equal("Olá, Tomé", texts.Get("greeting", "Tomé"));
        }
    }
}
