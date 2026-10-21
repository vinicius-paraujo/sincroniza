using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Sincroniza.Core.Tests.Saves {
    // Reads the save description embedded in the HKMP build the installer ships, which decides what players share.
    public class SharedSaveDataTests {
        private const string Resource = "Hkmp.Resource.save-data.json";

        private static readonly Lazy<JObject> Root = new Lazy<JObject>(Load);
        private static readonly Lazy<JObject> PlayerData = new Lazy<JObject>(() => (JObject) Root.Value["playerData"]);

        private static readonly string[] SharedFields = {
            "hasDash", "hasWalljump", "hasSuperDash", "hasShadowDash", "hasAcidArmour", "hasDoubleJump",
            "hasDreamNail", "hasDreamGate", "dreamNailUpgraded", "hasCyclone", "hasDashSlash", "hasUpwardSlash",
            "hasLantern", "hasTramPass", "hasCityKey", "hasSlykey", "hasWhiteKey", "hasLoveKey", "hasKingsBrand",
            "gotCharm_1", "gotCharm_40", "brokenCharm_23", "fragileHealth_unbreakable", "hasJournal", "hasMap",
            "slyVesselFrag3", "slyNotch1", "maxHealthBase", "heartPieces", "MPReserveMax", "vesselFragments",
            "charmSlots", "nailDamage", "nailSmithUpgrades", "fireballLevel", "quakeLevel", "screamLevel",
            "grimmChildLevel", "simpleKeys", "rancidEggs", "ore", "trinket1", "trinket4",
            "mapCrossroads", "mapAbyss", "placedMarkers_r", "spareMarkers_b", "scenesVisited", "scenesEncounteredDreamPlantC",
            "elderbugGaveFlower", "xunRewardGiven", "openedTramLower", "visitedGreenpath", "dreamReward1",
            "colosseumBronzeCompleted", "grubRewards", "stagPosition", "falseKnightOrbsCollected",
        };

        private static readonly string[] IndividualFields = {
            "health", "maxHealth", "healthBlue", "MPCharge", "MPReserve", "equippedCharms", "equippedCharm_1",
            "respawnScene", "respawnMarkerName", "shadeScene", "geoPool",
            "newDataCrawler", "newDatTraitorLord", "metElderbug", "marmConvo1", "elderbugSpeechSly", "elderbugHistory",
        };

        public static IEnumerable<object[]> Shared() => SharedFields.Select(field => new object[] { field });

        public static IEnumerable<object[]> Individual() => IndividualFields.Select(field => new object[] { field });

        [Theory]
        [MemberData(nameof(Shared))]
        public void Inventory_is_shared(string field) {
            Assert.True(PlayerData.Value.TryGetValue(field, out var entry), $"{field} is not synchronised");
            Assert.Equal("Server", (string) entry["SyncType"]);
        }

        // Absent from the description means not synchronised at all, which also keeps the value individual.
        [Theory]
        [MemberData(nameof(Individual))]
        public void The_body_of_each_player_stays_individual(string field) {
            if (PlayerData.Value.TryGetValue(field, out var entry)) {
                Assert.Equal("Player", (string) entry["SyncType"]);
            }
        }

        // A rest brings these enemies back; the server forgets their state only when they are marked.
        [Theory]
        [InlineData("Crossroads_01", "Zombie Runner", true)]
        [InlineData("Crossroads_01", "Bursting Zombie", true)]
        [InlineData("Crossroads_01", "Secret Mask", false)]
        [InlineData("Town", "Mines Lever", false)]
        public void Semi_persistent_room_objects_are_marked(string scene, string id, bool semiPersistent) {
            var entry = ((JArray) Root.Value["persistentBoolItems"])
                .Single(item => (string) item["Key"]["sceneName"] == scene && (string) item["Key"]["id"] == id);
            Assert.Equal(semiPersistent, (bool?) entry["Value"]["SemiPersistent"] ?? false);
        }

        private static JObject Load() {
            var assembly = Assembly.ReflectionOnlyLoadFrom(Payload());
            using (var stream = assembly.GetManifestResourceStream(Resource))
            using (var reader = new StreamReader(stream)) {
                return JObject.Parse(reader.ReadToEnd());
            }
        }

        private static string Payload() {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "installer"))) folder = folder.Parent;
            if (folder == null) throw new InvalidOperationException("The installer folder with the HKMP payload was not found.");
            return Path.Combine(folder.FullName, "installer", "src", "Sincroniza.Installer.Core", "Payload", "HKMP.dll");
        }
    }
}
