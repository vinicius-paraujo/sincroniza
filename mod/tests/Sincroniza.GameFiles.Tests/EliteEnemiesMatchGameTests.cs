using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// Checks the elite list against the base health of every enemy in the installed game: the list holds exactly
    /// the enemies of the common world at or above the threshold, apart from bosses and objects that only carry
    /// health without being enemies.
    /// </summary>
    public class EliteEnemiesMatchGameTests
    {
        // Godhome, dreams, the Colosseum, the White Palace and boss-only scenes are not the common world.
        private static readonly Regex OutsideCommonWorld = new Regex(@"^(GG_|Dream_|Room_Colosseum|Grimm_Nightmare|White_Palace)|_boss$");

        internal static string IndexPath => typeof(EliteEnemiesMatchGameTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "HealthIndex")?.Value;

        private static readonly Lazy<JObject> Elite = new Lazy<JObject>(() =>
            JObject.Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Difficulty", "elite-enemies.json"))));

        private static readonly Lazy<Dictionary<string, (int health, List<string> scenes)>> World = new Lazy<Dictionary<string, (int, List<string>)>>(() =>
            ((JObject)JObject.Parse(File.ReadAllText(IndexPath))["inimigos"]).Properties()
                .Select(enemy => (name: enemy.Name,
                    health: enemy.Value["hp"].Values<int>().Max(),
                    scenes: enemy.Value["cenas"].Values<string>().Where(scene => !OutsideCommonWorld.IsMatch(scene)).ToList()))
                .Where(enemy => enemy.scenes.Count > 0)
                .ToDictionary(enemy => enemy.name, enemy => (enemy.health, enemy.scenes)));

        private static int Threshold => Elite.Value["minimumHealth"].Value<int>();

        private static IEnumerable<string> Listed => Elite.Value["enemies"].Values<string>();

        private static HashSet<string> Bosses => new HashSet<string>(
            Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses"), "*.json")
                .SelectMany(file => JObject.Parse(File.ReadAllText(file))["bosses"].Values<string>()));

        [HealthIndexFact]
        public void Every_listed_enemy_lives_in_the_common_world_at_or_above_the_threshold()
        {
            var wrong = Listed.Where(name => !World.Value.TryGetValue(name, out var enemy) || enemy.health < Threshold).ToList();
            Assert.True(wrong.Count == 0, "Not common-world enemies at or above the threshold: " + string.Join(", ", wrong));
        }

        [HealthIndexFact]
        public void No_common_world_enemy_at_or_above_the_threshold_is_missing()
        {
            // Bosses still waiting for their fight file are named in the data, so a new one never slips in as elite.
            var excluded = new HashSet<string>(Listed.Concat(Bosses).Concat(Elite.Value["notEnemies"].Values<string>())
                .Concat(Elite.Value["bossesWithoutFight"].Values<string>()));
            var missing = World.Value.Where(enemy => enemy.Value.health >= Threshold && !excluded.Contains(enemy.Key))
                .Select(enemy => $"{enemy.Key} ({enemy.Value.health})").ToList();
            Assert.True(missing.Count == 0, "Common-world enemies at or above the threshold missing from the list: " + string.Join(", ", missing));
        }

        [HealthIndexFact]
        public void The_enemy_that_motivated_the_rule_is_elite()
        {
            Assert.Contains("Zombie Guard", Listed);
            Assert.Equal(70, World.Value["Zombie Guard"].health);
        }
    }

    public sealed class HealthIndexFactAttribute : FactAttribute
    {
        public HealthIndexFactAttribute()
        {
            if (string.IsNullOrEmpty(EliteEnemiesMatchGameTests.IndexPath) || !File.Exists(EliteEnemiesMatchGameTests.IndexPath))
                Skip = "Health index not found. Set SincronizaHealthIndex to check the elite list against the installed game.";
        }
    }
}
