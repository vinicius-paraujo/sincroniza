using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;

namespace Sincroniza.Client.Bosses
{
    /// <summary>
    /// Loads the boss fight files embedded in this assembly. A broken file is reported and skipped,
    /// so one bad description never disables the other fights.
    /// </summary>
    public static class EmbeddedBossLoader
    {
        private const string ResourcePrefix = "Sincroniza.Bosses.";

        public static BossCatalog Load(ILog log)
        {
            var assembly = Assembly.GetExecutingAssembly();
            var fights = new List<BossFight>();

            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith(ResourcePrefix))
                {
                    continue;
                }

                var fight = Read(assembly, name);
                var problems = BossFightValidator.Problems(fight);
                if (problems.Count > 0)
                {
                    log.Error($"Boss file {name} skipped: {string.Join("; ", problems)}.");
                    continue;
                }

                fights.Add(fight);
            }

            log.Info($"Loaded {fights.Count} boss fights.");
            return new BossCatalog(fights);
        }

        private static BossFight Read(Assembly assembly, string resourceName)
        {
            using (var stream = assembly.GetManifestResourceStream(resourceName))
            using (var reader = new StreamReader(stream))
            {
                return JsonConvert.DeserializeObject<BossFight>(reader.ReadToEnd());
            }
        }
    }
}
