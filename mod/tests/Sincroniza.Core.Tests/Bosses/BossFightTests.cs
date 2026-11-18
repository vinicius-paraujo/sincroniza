using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses
{
    public class BossFightTests
    {
        private static BossFight Valid() => new BossFight
        {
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
        public void A_route_that_does_not_confirm_arrival_requires_native_cleanup()
        {
            var fight = Valid(); fight.Starts[0].CountsArrival = false;
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("cleanup"));
            fight.Starts[0].RearmState = "End"; Assert.Empty(BossFightValidator.Problems(fight));
        }

        [Theory]
        [InlineData("xero")]
        [InlineData("gorb")]
        [InlineData("elder-hu")]
        [InlineData("no-eyes")]
        [InlineData("marmu")]
        [InlineData("galien")]
        [InlineData("markoth")]
        public void Each_dream_warrior_requires_the_dream_nail_route(string id)
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", id + ".json");
            var fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(path));
            Assert.False(fight.AreaArrival);
            var confirmation = Assert.Single(fight.Starts, start => start.CountsArrival);
            Assert.Equal("To Fight", confirmation.FromState); Assert.Equal("FINISHED", confirmation.Event);
            Assert.All(fight.Starts.Where(start => !start.CountsArrival), start => Assert.Equal("End", start.RearmState));
        }

        // These bosses wake from an area of their own, and HKMP runs a boss only on the scene host; without the
        // area named, no other player could begin the fight.
        [Theory]
        [InlineData("hornet-1", "Hornet Boss 1", "Refight Ready", "Refight Range")]
        [InlineData("hornet-2", "Hornet Boss 2", "Refight Ready", "Refight Range")]
        [InlineData("brooding-mawlek", "Mawlek Body", "Dormant", "Alert Range New")]
        [InlineData("massive-moss-charger", "Mega Moss Charger", "Sleep", "Wake Range")]
        [InlineData("massive-moss-charger", "Mega Moss Charger", "Hidden", "Wake Range")]
        public void A_boss_woken_by_its_own_area_names_that_area(string id, string boss, string state, string sensor)
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", id + ".json");
            var fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(path));
            var start = Assert.Single(fight.Starts, item => item.Object == boss && item.FromState == state);
            Assert.Equal(sensor, start.Sensor);
        }

        [Fact]
        public void A_required_hit_cannot_be_confirmed_by_presence()
        {
            var fight = Valid(); fight.RequiresHit = true; fight.AreaArrival = true;
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("area arrival"));
        }

        [Theory]
        [InlineData("gruz-mother")]
        [InlineData("vengefly-king")]
        [InlineData("flukemarm")]
        public void Sleeping_hit_bosses_require_an_individual_hit(string id)
        {
            var fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", id + ".json")));
            Assert.True(fight.RequiresHit); Assert.False(fight.AreaArrival);
        }

        [Fact]
        public void Mantis_challenge_counts_only_after_native_eligibility_and_rearms_to_interaction()
        {
            var fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", "mantis-lords.json")));
            Assert.False(fight.AreaArrival);
            var start = Assert.Single(fight.Starts);
            Assert.Equal("Can Talk?", start.FromState); Assert.Equal("FINISHED", start.Event);
            Assert.Equal("Idle 2", start.RearmState);
        }

        [Theory]
        [InlineData("")]
        [InlineData("HIT")]
        public void An_early_end_must_be_another_event_than_the_start(string earlyEnd)
        {
            var fight = Valid(); fight.Starts[0].Event = "HIT"; fight.Starts[0].EarlyEnd = earlyEnd;
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("early end"));
            fight.Starts[0].EarlyEnd = "KILLED"; Assert.Empty(BossFightValidator.Problems(fight));
        }

        // Nosk's room shuts gate after gate behind whoever goes first, so every gate on the way waits for everyone to
        // pass it, and the group waits for the fight in front of the boss, which wakes as a knight comes near.
        [Fact]
        public void Nosk_waits_in_front_of_the_boss_and_keeps_its_corridor_open()
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", "nosk.json");
            var fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(path));
            Assert.Equal(new[] { "Hollow Idle TRANSFORM Alert Range", "Encountered WAKE Alert Range Encountered" },
                fight.Starts.Select(start => $"{start.FromState} {start.Event} {start.Sensor}"));
            Assert.All(fight.Starts, start => Assert.Equal("Mimic Spider", start.Object));
            Assert.True(fight.AreaArrival);
            Assert.Equal(new[] { "Battle Gate Deepnest (4)", "Battle Gate Deepnest (5)" }, fight.WaitGate.Gates);
            Assert.Equal(5, fight.Mimics.Count);
            Assert.Equal(new[] { "Gate Closer", "Gate Closer (1)", "Gate Closer (2)", "Gate Closer (3)", "Gate Closer (4)" }, fight.Corridor);
            Assert.Equal(new[] { "Mimic Spider/Climb" }, fight.LateMachines.Select(late => late.Object + "/" + late.Fsm));
        }

        [Fact]
        public void A_late_machine_needs_its_object_and_machine()
        {
            var fight = Valid();
            fight.LateMachines.Add(new LateMachine { Object = "Mimic Spider", Fsm = "Climb" });
            Assert.Empty(BossFightValidator.Problems(fight));
            fight.LateMachines[0].Fsm = "";
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("late machine"));
        }

        [Fact]
        public void A_corridor_trigger_needs_a_name_once()
        {
            var fight = Valid();
            fight.Corridor.Add("Gate Closer (1)");
            Assert.Empty(BossFightValidator.Problems(fight));
            fight.Corridor.Add("Gate Closer (1)");
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("more than once"));
            fight.Corridor[1] = " ";
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("needs a name"));
        }

        [Fact]
        public void A_mimic_needs_its_scene_and_object_once()
        {
            var fight = Valid();
            fight.Mimics.Add(new MimicSpot { Scene = "Deepnest_31", Object = "Mimic Spider Fake1" });
            Assert.Empty(BossFightValidator.Problems(fight));
            fight.Mimics.Add(new MimicSpot { Scene = "Deepnest_31", Object = "Mimic Spider Fake1" });
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("more than once"));
            fight.Mimics[1] = new MimicSpot { Scene = "", Object = "Knight Idle" };
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("scene and an object"));
        }

        [Fact]
        public void A_lock_needs_its_object_and_event_and_one_until_the_end_needs_an_end_state()
        {
            var fight = Valid();
            fight.Locks.Add(new FightLock { Object = "Grub Bottle", Event = "NAIL HIT", Until = LockUntil.End });
            fight.End = new FightEnd { Kind = FightEndKind.BossesDefeated };
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("locked until the end"));
            fight.End = new FightEnd { Kind = FightEndKind.FsmState, Object = "Battle Scene", Fsm = "Control", State = "Open" };
            Assert.Empty(BossFightValidator.Problems(fight));
            fight.Locks.Add(new FightLock { Object = "chandelier", Until = LockUntil.Start });
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("object and an event"));
            fight.Locks[1].Event = "HIT";
            Assert.Empty(BossFightValidator.Problems(fight));
            fight.ArenaEnemies.Add(" ");
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("need a name"));
        }

        [Fact]
        public void A_wait_gate_needs_at_least_one_battle_gate()
        {
            var fight = Valid(); fight.AreaArrival = true;
            fight.WaitGate = new WaitGateSettings { Exit = "left1", Gates = new List<string>() };
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("battle gates"));
            fight.WaitGate.Gates.Add("Battle Gate"); Assert.Empty(BossFightValidator.Problems(fight));
            // A room the arena closes without gates has its area set from an anchor instead.
            fight.WaitGate.Gates.Clear(); fight.WaitGate.Anchor = new ArenaSpot { X = 10f, Y = 5f };
            Assert.Empty(BossFightValidator.Problems(fight));
        }

        [Fact]
        public void A_complete_fight_has_no_problems()
        {
            Assert.Empty(BossFightValidator.Problems(Valid()));
        }

        [Fact]
        public void A_fight_ended_by_defeat_needs_no_state()
        {
            var fight = Valid();
            fight.End = new FightEnd { Kind = FightEndKind.BossesDefeated };
            Assert.Empty(BossFightValidator.Problems(fight));
        }

        [Fact]
        public void An_ordinary_encounter_can_wait_without_changing_enemy_damage_or_targets()
        {
            var fight = Valid();
            fight.Bosses.Clear();
            Assert.Empty(BossFightValidator.Problems(fight));
        }

        [Fact]
        public void An_ordinary_encounter_cannot_end_by_an_empty_list_of_defeats()
        {
            var fight = Valid();
            fight.Bosses.Clear();
            fight.End = new FightEnd { Kind = FightEndKind.BossesDefeated };
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("fsmState"));
        }

        [Fact]
        public void An_ordinary_encounter_cannot_override_enemy_targeting()
        {
            var fight = Valid();
            fight.Bosses.Clear();
            fight.Targets.Add(new BossTarget
            {
                Object = "Moss Knight B",
                Fsm = "Moss Knight Control",
                Variables = new List<string> { "Hero" },
                SelectStates = new List<string> { "Idle" },
            });
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("cannot change targets"));
        }

        [Theory]
        [InlineData("False Knight")]
        [InlineData("false_knight")]
        [InlineData("")]
        public void The_id_must_be_lowercase_words_with_hyphens(string id)
        {
            var fight = Valid();
            fight.Id = id;
            Assert.Contains(BossFightValidator.Problems(fight), p => p.Contains("id"));
        }

        [Fact]
        public void Every_missing_part_is_reported()
        {
            var problems = BossFightValidator.Problems(new BossFight());
            Assert.Contains(problems, p => p.Contains("scene"));
            Assert.Contains(problems, p => p.Contains("boss object"));
            Assert.Contains(problems, p => p.Contains("start"));
            Assert.Contains(problems, p => p.Contains("end"));
        }

        [Fact]
        public void An_incomplete_start_is_reported_by_position()
        {
            var fight = Valid();
            fight.Starts.Add(new FightStart { Object = "Gate" });
            Assert.Contains(BossFightValidator.Problems(fight), p => p.StartsWith("start 2"));
        }

        [Fact]
        public void An_fsm_state_end_needs_its_state()
        {
            var fight = Valid();
            fight.End.State = null;
            Assert.Contains(BossFightValidator.Problems(fight), p => p.Contains("fsmState"));
        }

        [Fact]
        public void The_catalog_finds_fights_by_scene()
        {
            var catalog = new BossCatalog(new[] { Valid() });
            Assert.Single(catalog.InScene("Crossroads_10"));
            Assert.Empty(catalog.InScene("Town"));
        }

        [Fact]
        public void The_catalog_rejects_repeated_ids()
        {
            Assert.Throws<ArgumentException>(() => new BossCatalog(new[] { Valid(), Valid() }));
        }

        [Fact]
        public void An_incomplete_target_is_rejected()
        {
            var fight = Valid();
            fight.Targets.Add(new BossTarget { Object = "False Knight New" });
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.StartsWith("target 1"));
        }

        [Fact]
        public void A_target_fsm_cannot_be_installed_twice()
        {
            var fight = Valid();
            var target = new BossTarget
            {
                Object = "False Knight New",
                Fsm = "FalseyControl",
                Variables = new List<string> { "Hero" },
                SelectStates = new List<string> { "Idle" },
            };
            fight.Targets.Add(target);
            fight.Targets.Add(target);
            Assert.Contains(BossFightValidator.Problems(fight), problem => problem.Contains("more than once"));
        }
    }

    /// <summary>
    /// Checks the fight files shipped with the client.
    /// </summary>
    public class ShippedBossFilesTests
    {
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");

        public static IEnumerable<object[]> Files() =>
            Directory.GetFiles(Folder, "*.json").Select(path => new object[] { Path.GetFileName(path) });

        private static BossFight Load(string file) =>
            JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(Folder, file)));

        [Theory]
        [MemberData(nameof(Files))]
        public void Every_file_is_complete(string file)
        {
            Assert.Empty(BossFightValidator.Problems(Load(file)));
        }

        [Theory]
        [InlineData("false-knight.json")]
        [InlineData("hornet-1.json")]
        [InlineData("mantis-lords.json")]
        public void The_representative_fights_define_target_bindings(string file)
        {
            Assert.NotEmpty(Load(file).Targets);
        }

        [Theory]
        [InlineData("gruz-mother")]
        [InlineData("brooding-mawlek")]
        [InlineData("vengefly-king")]
        [InlineData("massive-moss-charger")]
        [InlineData("soul-warrior")]
        [InlineData("soul-warrior-rematch")]
        [InlineData("traitor-lord")]
        [InlineData("collector")]
        [InlineData("broken-vessel")]
        [InlineData("nosk")]
        [InlineData("dung-defender")]
        [InlineData("flukemarm")]
        [InlineData("hive-knight")]
        [InlineData("hornet-2")]
        [InlineData("xero")]
        [InlineData("gorb")]
        [InlineData("elder-hu")]
        [InlineData("no-eyes")]
        [InlineData("marmu")]
        [InlineData("galien")]
        [InlineData("markoth")]
        public void Every_additional_world_boss_has_a_shipped_fight(string id)
        {
            Assert.NotEmpty(Load(id + ".json").Bosses);
        }

        [Theory]
        [InlineData("greenpath-moss-knight")]
        [InlineData("shaman-trial")]
        [InlineData("crossroads-aspid-arena")]
        [InlineData("crossroads-charm-arena")]
        [InlineData("city-house-encounter")]
        [InlineData("city-sentry-arena")]
        [InlineData("soul-sanctum-twister")]
        [InlineData("kings-station-arena")]
        [InlineData("fungal-ogre-arena")]
        [InlineData("fog-canyon-arena")]
        [InlineData("queens-gardens-arena")]
        [InlineData("deepnest-arena")]
        [InlineData("waterways-arena")]
        public void Ordinary_encounters_wait_without_enabling_boss_rules(string id)
        {
            var fight = Load(id + ".json");
            Assert.Empty(fight.Bosses);
            Assert.Empty(fight.Targets);
            Assert.Equal(FightEndKind.FsmState, fight.End.Kind);
        }

        // Fog Canyon's floor between the gates lies in a pit, nine units below the gates' base; the arena's own
        // trigger reaches down to 34.3. Measured in the game: gates at x 17.29 and 52.08, base 46.11.
        [Theory]
        [InlineData(34.4f, 37.4f, true)]
        [InlineData(34.4f, 33f, false)]
        public void Fog_canyon_counts_the_knights_in_its_pit(float x, float y, bool inside)
        {
            var gate = Load("fog-canyon-arena.json").WaitGate;
            Assert.Equal(inside, WaitArea.Contains(17.29f, 52.08f, 46.11f, gate.Height, x, y, gate.Below));
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void The_file_name_matches_the_id(string file)
        {
            Assert.Equal(Path.GetFileNameWithoutExtension(file), Load(file).Id);
        }

        [Fact]
        public void All_files_form_one_catalog()
        {
            var fights = Directory.GetFiles(Folder, "*.json").Select(path => Load(Path.GetFileName(path)));
            Assert.True(new BossCatalog(fights).All.Count >= 3);
        }
    }
}
