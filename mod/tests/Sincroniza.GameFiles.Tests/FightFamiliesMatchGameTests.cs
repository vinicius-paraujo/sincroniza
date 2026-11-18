using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// Only one fight per family is played end to end; the others inherit its approval because they behave the
    /// same way. These tests keep that inheritance honest: a fight that changes shape, a new fight with no family,
    /// or a boss with its own handling slipping into a family all fail here instead of going unnoticed.
    /// </summary>
    public class FightFamiliesMatchGameTests
    {
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");
        private static readonly FamilyRegistry Registry = JsonConvert.DeserializeObject<FamilyRegistry>(
            File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fight-families.json")));

        public static IEnumerable<object[]> Fights() =>
            Directory.GetFiles(Folder, "*.json").Select(path => new object[] { Path.GetFileNameWithoutExtension(path) });

        public static IEnumerable<object[]> Families() => Registry.Families.Select(family => new object[] { family.BaseCase });

        private static BossFight Load(string id) =>
            JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(Folder, id + ".json")));

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_fight_has_the_signature_of_its_family(string id)
        {
            Assert.True(GameIndex.Current.SignatureFacts != null, "The game index has no signature facts; regenerate it with fsmindice.py.");
            var families = Registry.Families.Where(family => family.Members.Contains(id)).ToList();
            // A boss with a card of its own is played end to end there and inherits from no family.
            if (Registry.OwnCards.Contains(id))
            {
                Assert.Empty(families);
                return;
            }
            Assert.True(families.Count == 1, $"{id} belongs to {families.Count} families");
            Assert.Equal(families[0].Key, FightSignature.Key(Load(id), GameIndex.Current));
        }

        [Theory]
        [MemberData(nameof(Fights))]
        public void No_fight_uses_a_scene_kept_for_a_boss_of_its_own(string id)
        {
            if (Registry.OwnCards.Contains(id)) return;
            var reserved = Load(id).Scenes.Intersect(Registry.ReservedScenes).ToList();
            Assert.True(reserved.Count == 0, $"{id} uses {string.Join(", ", reserved)}");
        }

        [Theory]
        [MemberData(nameof(Families))]
        public void Every_family_has_its_base_case_and_only_existing_fights(string baseCase)
        {
            var family = Registry.Families.Single(candidate => candidate.BaseCase == baseCase);
            Assert.Contains(baseCase, family.Members);
            Assert.All(family.Members, member => Assert.True(File.Exists(Path.Combine(Folder, member + ".json")), $"fight file {member}"));
        }

        [Fact]
        public void No_fight_is_in_two_families()
        {
            var repeated = Registry.Families.SelectMany(family => family.Members).GroupBy(member => member)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToList();
            Assert.Empty(repeated);
        }

        private sealed class FamilyRegistry
        {
            [JsonProperty("families")]
            public List<Family> Families { get; set; } = new List<Family>();

            [JsonProperty("reservedScenes")]
            public List<string> ReservedScenes { get; set; } = new List<string>();

            [JsonProperty("ownCards")]
            public List<string> OwnCards { get; set; } = new List<string>();
        }

        private sealed class Family
        {
            [JsonProperty("key")]
            public string Key { get; set; }

            [JsonProperty("baseCase")]
            public string BaseCase { get; set; }

            [JsonProperty("members")]
            public List<string> Members { get; set; } = new List<string>();
        }
    }
}
