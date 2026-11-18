using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Localization
{
    /// <summary>
    /// The texts of every loaded language, indexed by language code and key.
    /// </summary>
    public sealed class TextCatalog
    {
        private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _languages =
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public void Add(string languageCode, IReadOnlyDictionary<string, string> texts)
        {
            if (string.IsNullOrEmpty(languageCode))
            {
                throw new ArgumentException("A language code is required.", nameof(languageCode));
            }

            _languages[languageCode] = texts ?? throw new ArgumentNullException(nameof(texts));
        }

        public bool HasLanguage(string languageCode) =>
            languageCode != null && _languages.ContainsKey(languageCode);

        public bool TryGet(string languageCode, string key, out string text)
        {
            text = null;
            return languageCode != null
                   && _languages.TryGetValue(languageCode, out var texts)
                   && texts.TryGetValue(key, out text);
        }
    }
}
