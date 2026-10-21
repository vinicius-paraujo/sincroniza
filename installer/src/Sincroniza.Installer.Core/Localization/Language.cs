using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Installer.Core.Localization
{
    public sealed class Language
    {
        private Language(string id, string nativeName)
        {
            Id = id;
            NativeName = nativeName;
        }

        public string Id { get; }

        /// <summary>Each language is listed in its own name, so users find theirs without reading another language.</summary>
        public string NativeName { get; }

        public static readonly Language English = new Language("en", "English");
        public static readonly Language PortugueseBrazil = new Language("pt-BR", "Português (Brasil)");

        public static readonly IReadOnlyList<Language> Supported = new[] { English, PortugueseBrazil };

        /// <summary>English is the fallback because every text is guaranteed to exist in it.</summary>
        public static Language Fallback => English;

        public static Language FromId(string id) => Supported.FirstOrDefault(l => l.Id == id);

        public static Language FromCulture(CultureInfo culture) =>
            culture.TwoLetterISOLanguageName == "pt" ? PortugueseBrazil : Fallback;
    }
}
