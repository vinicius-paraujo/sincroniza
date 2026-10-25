using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Settings
{
    /// <summary>
    /// Edits boolean keys in place instead of re-serializing, so the rest of the file, including the
    /// player's AuthKey, stays byte-for-byte identical.
    /// </summary>
    public static class JsonBooleanEditor
    {
        public static string Set(string json, string key, bool value) =>
            SetValue(json, key, value ? "true" : "false");

        public static string SetNested(string json, string section, string key, bool value)
        {
            var values = Parse(json);
            values.TryGetValue(section, out var contents);
            if (contents != null && !(contents is Dictionary<string, object>))
            {
                throw new FormatException(Localizer.Get("error.settings.format"));
            }

            var span = FindValue(json, section);
            var before = contents == null ? "{}" : json.Substring(span.Value.Start, span.Value.End - span.Value.Start);
            var after = Set(before, key, value);
            EnsureOnlyKeysChanged(before, after, new[] { key });
            return SetValue(json, section, after);
        }

        private static string SetValue(string json, string key, string literal)
        {
            Parse(json);
            var existing = FindValue(json, key);
            if (existing.HasValue)
            {
                return json.Remove(existing.Value.Start, existing.Value.End - existing.Value.Start)
                    .Insert(existing.Value.Start, literal);
            }

            var brace = json.IndexOf('{');
            if (brace < 0)
            {
                throw new FormatException(Localizer.Get("error.settings.format"));
            }

            var separator = json.IndexOf('"', brace) >= 0 ? "," : string.Empty;
            return json.Insert(brace + 1, $"{Environment.NewLine}  \"{key}\": {literal}{separator}");
        }

        private static (int Start, int End)? FindValue(string json, string key)
        {
            var position = SkipWhitespace(json, json.IndexOf('{') + 1);
            (int Start, int End)? found = null;
            while (position < json.Length && json[position] != '}')
            {
                var nameEnd = StringEnd(json, position);
                var name = new JavaScriptSerializer().Deserialize<string>(json.Substring(position, nameEnd - position));
                var colon = SkipWhitespace(json, nameEnd);
                var start = SkipWhitespace(json, colon + 1);
                var end = ValueEnd(json, start);
                if (name == key)
                {
                    // Duplicate keys have ambiguous meaning across JSON readers; do not choose one silently.
                    if (found.HasValue)
                    {
                        throw new FormatException(Localizer.Get("error.settings.format"));
                    }

                    found = (start, end);
                }

                position = SkipWhitespace(json, end);
                if (position < json.Length && json[position] == ',')
                {
                    position = SkipWhitespace(json, position + 1);
                }
            }

            return found;
        }

        private static int ValueEnd(string json, int position)
        {
            var depth = 0;
            for (var i = position; i < json.Length; i++)
            {
                var ch = json[i];
                if (ch == '"')
                {
                    i = StringEnd(json, i) - 1;
                    if (depth == 0) return i + 1;
                }
                else if (ch == '{' || ch == '[') depth++;
                else if (ch == '}' || ch == ']')
                {
                    if (depth == 0) return i;
                    if (--depth == 0) return i + 1;
                }
                else if (depth == 0 && (ch == ',' || char.IsWhiteSpace(ch))) return i;
            }

            return json.Length;
        }

        private static int StringEnd(string json, int position)
        {
            for (var i = position + 1; i < json.Length; i++)
            {
                if (json[i] == '\\') i++;
                else if (json[i] == '"') return i + 1;
            }

            throw new FormatException(Localizer.Get("error.settings.format"));
        }

        private static int SkipWhitespace(string json, int position)
        {
            while (position < json.Length && char.IsWhiteSpace(json[position])) position++;
            return position;
        }

        public static IReadOnlyDictionary<string, object> Parse(string json) =>
            new JavaScriptSerializer { MaxJsonLength = int.MaxValue }
                .Deserialize<Dictionary<string, object>>(json.TrimStart('﻿'))
            ?? new Dictionary<string, object>();

        /// <summary>
        /// The write scope must remain verifiable even when the settings contain unknown options.
        /// </summary>
        public static void EnsureOnlyKeysChanged(string before, string after, IEnumerable<string> allowedKeys)
        {
            var allowed = new HashSet<string>(allowedKeys);
            var a = Parse(before);
            var b = Parse(after);
            var serializer = new JavaScriptSerializer();
            foreach (var key in a.Keys.Union(b.Keys).Where(k => !allowed.Contains(k)))
            {
                a.TryGetValue(key, out var oldValue);
                b.TryGetValue(key, out var newValue);
                if (serializer.Serialize(oldValue) != serializer.Serialize(newValue))
                {
                    throw new InvalidOperationException(Localizer.Get("error.settings.unmanaged"));
                }
            }
        }
    }
}
