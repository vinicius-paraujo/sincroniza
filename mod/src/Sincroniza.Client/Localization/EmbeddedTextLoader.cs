using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Sincroniza.Core.Localization;

namespace Sincroniza.Client.Localization
{
    /// <summary>
    /// Loads the per-language text files embedded in this assembly into a catalog.
    /// </summary>
    public static class EmbeddedTextLoader
    {
        private const string ResourcePrefix = "Sincroniza.Strings.";
        private const string ResourceSuffix = ".json";

        public static TextCatalog Load()
        {
            var catalog = new TextCatalog();
            var assembly = Assembly.GetExecutingAssembly();

            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith(ResourcePrefix) || !name.EndsWith(ResourceSuffix))
                {
                    continue;
                }

                var languageCode = name.Substring(
                    ResourcePrefix.Length,
                    name.Length - ResourcePrefix.Length - ResourceSuffix.Length
                );
                catalog.Add(languageCode, Read(assembly, name));
            }

            return catalog;
        }

        private static IReadOnlyDictionary<string, string> Read(Assembly assembly, string resourceName)
        {
            using (var stream = assembly.GetManifestResourceStream(resourceName))
            using (var reader = new StreamReader(stream))
            {
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
            }
        }
    }
}
