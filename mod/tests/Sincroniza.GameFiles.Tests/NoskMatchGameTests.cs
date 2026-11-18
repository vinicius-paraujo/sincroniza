using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// Nosk's room shuts gate after gate behind the knight, and knights that pose as the player run ahead in the
    /// rooms before it. Sincroniza keeps each gate open until everyone has passed it, waits in front of the boss and
    /// dresses those knights as a drawn player, so it relies on these pieces being the ones known.
    /// </summary>
    public class NoskMatchGameTests
    {
        private static readonly string[] Scenes = { "Deepnest_32" };

        private static BossFight Nosk() => JsonConvert.DeserializeObject<BossFight>(
            File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", "nosk.json")));

        [GameIndexFact]
        public void Every_trigger_on_the_way_shuts_a_gate()
        {
            foreach (var trigger in new[] { "Gate Closer", "Gate Closer (1)", "Gate Closer (2)", "Gate Closer (3)", "Gate Closer (4)" })
            {
                var states = GameIndex.Current.Fsm(Scenes, trigger, "Close");
                Assert.True(states != null, trigger);
                Assert.Contains("HIT", states["Detect"]);
                Assert.Contains(GameIndex.Current.Actions(Scenes, trigger, "Close", "Close"), action => action.StartsWith("SendEventByName"));
            }
        }

        // Each trigger on the way is held at its own detection and finds its gate through its own machine.
        [GameIndexFact]
        public void Every_trigger_of_the_corridor_names_the_gate_it_shuts()
        {
            foreach (var trigger in Nosk().Corridor)
            {
                Assert.True(GameIndex.Current.HasTargetReference(Scenes, trigger, "Close", "Gate"), trigger);
                Assert.Contains("HIT", GameIndex.Current.Fsm(Scenes, trigger, "Close")["Detect"]);
            }
        }

        // The fight waits where the boss sets itself off as a knight comes near.
        [GameIndexFact]
        public void Every_start_is_a_transition_of_the_boss()
        {
            foreach (var start in Nosk().Starts)
                Assert.Contains(start.Event, GameIndex.Current.Fsm(Scenes, start.Object, start.Fsm)[start.FromState]);
        }

        // The climb that lifts the boss over steps runs beside its main machine and must keep running after it.
        [GameIndexFact]
        public void Every_late_machine_is_on_its_object()
        {
            foreach (var late in Nosk().LateMachines)
                Assert.True(GameIndex.Current.Fsm(Scenes, late.Object, late.Fsm) != null, late.Object + "/" + late.Fsm);
        }

        [GameIndexFact]
        public void The_boss_starts_by_its_disguise_the_first_time_and_by_its_wake_afterwards()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Mimic Spider", "Mimic Spider");
            Assert.NotNull(states);
            Assert.Contains("TRANSFORM", states["Hollow Idle"]);
            Assert.Contains("WAKE", states["Encountered"]);
            var arena = GameIndex.Current.Fsm(Scenes, "Battle Scene", "Battle Scene");
            Assert.Contains("ENCOUNTERED", arena["Init"]);
        }

        [GameIndexFact]
        public void The_shell_of_the_boss_opens_only_once_it_shows_itself()
        {
            string[] Shell(string state) => (GameIndex.Current.Actions(Scenes, "Mimic Spider", "Mimic Spider", state)
                ?? new System.Collections.Generic.List<string>()).Where(action => action.StartsWith("SetInvincible ")).ToArray();
            Assert.Equal(new[] { "SetInvincible Invincible=false" }, Shell("Roar End"));
            Assert.Equal(new[] { "SetInvincible Invincible=false" }, Shell("Wake"));
        }

        [GameIndexFact]
        public void Every_mimic_poses_as_a_knight_the_way_the_disguise_expects()
        {
            foreach (var spot in Nosk().Mimics.Where(spot => spot.Object != "Knight Idle"))
            {
                var states = GameIndex.Current.Fsm(new[] { spot.Scene }, spot.Object, "Control");
                Assert.True(states != null, spot.Key);
                // Its trigger leads to running off or vanishing; those are the states shared with the room.
                Assert.True(states.ContainsKey("Run") || states.ContainsKey("Disappear"), $"{spot.Key} has no appearance");
                Assert.True(states.ContainsKey("Detect"), $"{spot.Key} has no trigger");
            }
            // The bait in the arena runs no machine of its own; the boss's disguise switches it off when it shows itself.
            Assert.Contains(GameIndex.Current.Actions(Scenes, "Mimic Spider", "Mimic Spider", "Trans 1"), action => action.StartsWith("ActivateGameObject"));
        }
    }
}
