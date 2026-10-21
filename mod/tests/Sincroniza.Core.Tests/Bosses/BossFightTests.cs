using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses {
    public class BossFightTests {
        private static BossFight Valid() => new BossFight {
            Id = "false-knight",
            Name = "False Knight",
            Scenes = new List<string> { "Crossroads_10" },
            Starts = new List<FightStart> {
                new FightStart { Object = "Battle Scene", Fsm = "Battle Control", FromState = "Detect", Event = "START" },
            },
            End = new FightEnd { Kind = FightEndKind.FsmState, Object = "Battle Scene", Fsm = "Battle Control", State = "End" },
            Bosses = new List<string> { "False Knight New" },
        };

        [Fact]
        public void A_complete_fight_has_no_problems() {
            Assert.Empty(BossFightValidator.Problems(Valid()));
        }

        [Fact]
        public void A_fight_ended_by_defeat_needs_no_state() {
            var fight = Valid();
            fight.End = new FightEnd { Kind = FightEndKind.BossesDefeated };
            Assert.Empty(BossFightValidator.Problems(fight));
        }

        [Theory]
        [InlineData("False Knight")]
        [InlineData("false_knight")]
        [InlineData("")]
        public void The_id_must_be_lowercase_words_with_hyphens(string id) {
            var fight = Valid();
            fight.Id = id;
            Assert.Contains(BossFightValidator.Problems(fight), p => p.Contains("id"));
        }

        [Fact]
        public void Every_missing_part_is_reported() {
            var problems = BossFightValidator.Problems(new BossFight());
            Assert.Contains(problems, p => p.Contains("scene"));
            Assert.Contains(problems, p => p.Contains("boss object"));
            Assert.Contains(problems, p => p.Contains("start"));
            Assert.Contains(problems, p => p.Contains("end"));
        }

        [Fact]
        public void An_incomplete_start_is_reported_by_position() {
            var fight = Valid();
            fight.Starts.Add(new FightStart { Object = "Gate" });
            Assert.Contains(BossFightValidator.Problems(fight), p => p.StartsWith("start 2"));
        }

        [Fact]
        public void An_fsm_state_end_needs_its_state() {
            var fight = Valid();
            fight.End.State = null;
            Assert.Contains(BossFightValidator.Problems(fight), p => p.Contains("fsmState"));
        }

        [Fact]
        public void The_catalog_finds_fights_by_scene() {
            var catalog = new BossCatalog(new[] { Valid() });
            Assert.Single(catalog.InScene("Crossroads_10"));
            Assert.Empty(catalog.InScene("Town"));
        }

        [Fact]
        public void The_catalog_rejects_repeated_ids() {
            Assert.Throws<ArgumentException>(() => new BossCatalog(new[] { Valid(), Valid() }));
        }

        [Fact]
        public void An_incomplete_target_is_rejected() {
            var fight = Valid();
            fight.Targets.Add(new BossTarget { Object = "False Knight New" });
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.StartsWith("target 1"));
        }

        [Fact]
        public void A_target_fsm_cannot_be_installed_twice() {
            var fight = Valid();
            var target = new BossTarget {
                Object = "False Knight New", Fsm = "FalseyControl",
                Variables = new List<string> { "Hero" }, SelectStates = new List<string> { "Idle" },
            };
            fight.Targets.Add(target);
            fight.Targets.Add(target);
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("more than once"));
        }
    }

    /// <summary>
    /// Checks the fight files shipped with the client.
    /// </summary>
    public class ShippedBossFilesTests {
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");

        public static IEnumerable<object[]> Files() =>
            Directory.GetFiles(Folder, "*.json").Select(path => new object[] { Path.GetFileName(path) });

        private static BossFight Load(string file) =>
            JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(Folder, file)));

        [Theory]
        [MemberData(nameof(Files))]
        public void Every_file_is_complete(string file) {
            Assert.Empty(BossFightValidator.Problems(Load(file)));
        }

        [Theory]
        [InlineData("false-knight.json")]
        [InlineData("hornet-1.json")]
        [InlineData("mantis-lords.json")]
        public void The_representative_fights_define_target_bindings(string file) {
            Assert.NotEmpty(Load(file).Targets);
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void The_file_name_matches_the_id(string file) {
            Assert.Equal(Path.GetFileNameWithoutExtension(file), Load(file).Id);
        }

        [Fact]
        public void All_files_form_one_catalog() {
            var fights = Directory.GetFiles(Folder, "*.json").Select(path => Load(Path.GetFileName(path)));
            Assert.True(new BossCatalog(fights).All.Count >= 3);
        }
    }
}
