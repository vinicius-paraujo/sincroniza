using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Newtonsoft.Json;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// The arena editor clears what the save keeps of a won fight before entering it, so every fight can be played
    /// again as on a first visit. A name the save does not have would leave the fight won without a word.
    /// </summary>
    public class FightDefeatsMatchGameTests
    {
        private sealed class Defeat
        {
            public List<string> Bools { get; set; } = new List<string>();
            public List<string> Ints { get; set; } = new List<string>();
            public List<string> Trues { get; set; } = new List<string>();
            public Dictionary<string, int> Values { get; set; } = new Dictionary<string, int>();
        }

        private static string Managed => typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GameManaged").Value;

        [GameIndexFact]
        public void Every_defeat_flag_the_editor_clears_is_a_field_of_the_save_of_its_kind()
        {
            var defeats = JsonConvert.DeserializeObject<Dictionary<string, Defeat>>(
                File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fight-defeats.json")));
            var ids = Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses"), "*.json")
                .Select(path => JsonConvert.DeserializeObject<Sincroniza.Core.Bosses.BossFight>(File.ReadAllText(path)).Id).ToList();
            // Arenas listed in the editor before their card adds a fight file count as known fights too.
            ids.AddRange(JsonConvert.DeserializeObject<List<Sincroniza.Core.Bosses.BossFight>>(
                File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pending-fights.json"))).Select(fight => fight.Id));
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                var fields = assembly.MainModule.Types.Single(type => type.Name == "PlayerData").Fields
                    .ToDictionary(field => field.Name, field => field.FieldType.FullName);
                var wrong = defeats.SelectMany(entry =>
                    entry.Value.Bools.Concat(entry.Value.Trues).Where(name => !fields.TryGetValue(name, out var type) || type != "System.Boolean")
                        .Concat(entry.Value.Values.Keys.Where(name => !fields.TryGetValue(name, out var type) || type != "System.Int32"))
                        .Concat(entry.Value.Ints.Where(name => !fields.TryGetValue(name, out var type) || type != "System.Int32"))
                        .Concat(ids.Contains(entry.Key) ? Enumerable.Empty<string>() : new[] { "unknown fight" })
                        .Select(name => $"{entry.Key}: {name}")).ToArray();
                Assert.Empty(wrong);
            }
        }
    }
}
