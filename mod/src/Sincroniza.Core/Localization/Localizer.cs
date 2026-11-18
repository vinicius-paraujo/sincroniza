using System;
using System.Globalization;

namespace Sincroniza.Core.Localization
{
    /// <summary>
    /// Resolves user-facing texts in the active language, falling back to English.
    /// </summary>
    public sealed class Localizer
    {
        private readonly TextCatalog _catalog;
        private readonly Func<string> _activeLanguage;

        /// <param name="activeLanguage">
        /// Read on every lookup, because the player can switch the game language at any time.
        /// </param>
        public Localizer(TextCatalog catalog, Func<string> activeLanguage)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _activeLanguage = activeLanguage ?? throw new ArgumentNullException(nameof(activeLanguage));
        }

        public string Get(string key, params object[] args)
        {
            if (!_catalog.TryGet(_activeLanguage(), key, out var text)
                && !_catalog.TryGet(LanguageCode.Fallback, key, out text))
            {
                // Showing the key keeps the game usable and makes the missing text obvious in testing.
                return key;
            }

            return args == null || args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
        }
    }
}
