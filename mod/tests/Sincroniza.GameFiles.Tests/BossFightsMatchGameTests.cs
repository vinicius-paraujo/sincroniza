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
    /// Every name a fight file uses must exist in the game, so a typo or a game update is caught here
    /// instead of during a fight.
    /// </summary>
    public class BossFightsMatchGameTests
    {
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");

        public static IEnumerable<object[]> Fights() =>
            Directory.GetFiles(Folder, "*.json").Select(path => new object[] { Path.GetFileNameWithoutExtension(path) });

        private static BossFight Load(string id) =>
            JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(Folder, id + ".json")));

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_scene_exists(string id)
        {
            var fight = Load(id);
            Assert.All(fight.Scenes, scene => Assert.True(GameIndex.Current.Scenes.ContainsKey(scene), $"scene {scene}"));
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_start_leaves_its_state_through_its_event(string id)
        {
            var fight = Load(id);
            foreach (var start in fight.Starts)
            {
                var states = GameIndex.Current.Fsm(fight.Scenes, start.Object, start.Fsm);
                Assert.True(states != null, $"FSM {start.Object} / {start.Fsm}");
                Assert.True(states.ContainsKey(start.FromState), $"state {start.FromState} in {start.Fsm}");
                Assert.Contains(start.Event, states[start.FromState]);
                if (start.RearmState != null) Assert.True(states.ContainsKey(start.RearmState), $"rearm state {start.RearmState} in {start.Fsm}");
            }
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_start_sensor_is_an_area_of_the_room(string id)
        {
            var fight = Load(id);
            foreach (var start in fight.Starts.Where(start => start.Sensor != null))
                Assert.True(GameIndex.Current.HasObject(fight.Scenes, start.Sensor), $"sensor {start.Sensor} of {start.Object}");
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_wait_gate_is_a_battle_gate_of_the_room(string id)
        {
            var fight = Load(id);
            if (fight.WaitGate == null) return;
            foreach (var gate in fight.WaitGate.Gates)
            {
                var cut = gate.IndexOf('/');
                var scenes = cut < 0 ? fight.Scenes : new System.Collections.Generic.List<string> { gate.Substring(0, cut) };
                Assert.True(cut < 0 || fight.Scenes.Contains(scenes[0]), $"battle gate {gate} names a scene of another fight");
                Assert.True(GameIndex.Current.Fsm(scenes, cut < 0 ? gate : gate.Substring(cut + 1), "BG Control") != null, $"battle gate {gate}");
            }
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void The_end_state_exists(string id)
        {
            var fight = Load(id);
            if (fight.End.Kind != FightEndKind.FsmState)
            {
                return;
            }

            var states = GameIndex.Current.Fsm(fight.Scenes, fight.End.Object, fight.End.Fsm);
            Assert.True(states != null, $"FSM {fight.End.Object} / {fight.End.Fsm}");
            Assert.True(states.ContainsKey(fight.End.State), $"state {fight.End.State}");
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_boss_object_exists(string id)
        {
            var fight = Load(id);
            Assert.All(fight.Bosses, boss => Assert.True(GameIndex.Current.HasObject(fight.Scenes, boss), $"boss {boss}"));
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_damage_object_has_a_health_manager(string id)
        {
            var fight = Load(id);
            Assert.All(fight.Bosses, boss => Assert.True(GameIndex.Current.HasHealth(fight.Scenes, boss), $"health manager {boss}"));
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_target_preparation_state_exists(string id)
        {
            var fight = Load(id);
            foreach (var target in fight.Targets)
            {
                var states = GameIndex.Current.Fsm(fight.Scenes, target.Object, target.Fsm);
                Assert.True(states != null, $"target FSM {target.Object} / {target.Fsm}");
                Assert.All(target.SelectStates, state => Assert.True(states.ContainsKey(state), $"target state {target.Object} / {state}"));
            }
        }

        [GameIndexTheory]
        [MemberData(nameof(Fights))]
        public void Every_target_reference_is_used_by_the_fsm(string id)
        {
            var fight = Load(id);
            foreach (var target in fight.Targets)
            {
                Assert.All(target.Variables, variable => Assert.True(
                    GameIndex.Current.HasTargetReference(fight.Scenes, target.Object, target.Fsm, variable),
                    $"target reference {target.Object} / {target.Fsm} / {variable}"));
            }
        }
    }
}
