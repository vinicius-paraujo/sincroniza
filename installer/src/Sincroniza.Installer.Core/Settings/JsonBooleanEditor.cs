using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
        public static string Set(string json, string key, bool value)
        {
            var literal = value ? "true" : "false";
            var existing = new Regex("(\"" + Regex.Escape(key) + "\"\\s*:\\s*)(true|false)");
            if (existing.IsMatch(json))
            {
                return existing.Replace(json, m => m.Groups[1].Value + literal, 1);
            }

            var brace = json.IndexOf('{');
            if (brace < 0)
            {
                throw new FormatException(Localizer.Get("error.settings.format"));
            }

            var separator = json.IndexOf('"', brace) >= 0 ? "," : string.Empty;
            return json.Insert(brace + 1, $"{Environment.NewLine}  \"{key}\": {literal}{separator}");
        }

        public static IReadOnlyDictionary<string, object> Parse(string json) =>
            new JavaScriptSerializer { MaxJsonLength = int.MaxValue }
                .Deserialize<Dictionary<string, object>>(json.TrimStart('﻿'))
            ?? new Dictionary<string, object>();

        /// <summary>
        /// A regex edit could in theory touch a nested key with the same name; this check makes that impossible to ship.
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
