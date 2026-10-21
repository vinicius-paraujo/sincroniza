using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace Sincroniza.Installer.Core.Localization
{
    /// <summary>
    /// Process-wide like CultureInfo.CurrentUICulture: the language is a property of the whole session,
    /// and passing it through every constructor would add noise without adding flexibility.
    /// </summary>
    public static class Localizer
    {
        private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Tables =
            new Dictionary<string, IReadOnlyDictionary<string, string>>();

        private static Language _current = Language.Fallback;

        public static event Action Changed;

        public static Language Current
        {
            get => _current;
            set
            {
                if (value == null || value == _current)
                {
                    return;
                }

                _current = value;
                Changed?.Invoke();
            }
        }

        public static string Get(string key, params object[] args)
        {
            var template = Lookup(_current, key) ?? Lookup(Language.Fallback, key) ?? key;
            return args.Length == 0 ? template : string.Format(CultureInfo.InvariantCulture, template, args);
        }

        private static string Lookup(Language language, string key) =>
            Table(language).TryGetValue(key, out var text) ? text : null;

        private static IReadOnlyDictionary<string, string> Table(Language language)
        {
            lock (Tables)
            {
                if (!Tables.TryGetValue(language.Id, out var table))
                {
                    table = Load(language.Id);
                    Tables[language.Id] = table;
                }

                return table;
            }
        }

        private static IReadOnlyDictionary<string, string> Load(string id)
        {
            using (var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"strings/{id}.json"))
            {
                if (stream == null)
                {
                    return new Dictionary<string, string>();
                }

                using (var reader = new StreamReader(stream))
                {
                    return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
                }
            }
        }
    }
}
