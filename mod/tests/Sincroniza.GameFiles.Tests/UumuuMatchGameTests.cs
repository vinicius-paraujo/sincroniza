using System.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// Uumuu is shut in a shell that refuses every hit, and Quirrel's strike opens it for a few seconds. Sincroniza
    /// adds no code of its own for that: the game refuses hits on the shell before the damage is divided. These
    /// tests keep the pieces that design relies on, so a change to the fight shows up here.
    /// </summary>
    public class UumuuMatchGameTests
    {
        private static readonly string[] Scenes = { "Fungus3_archive_02", "Fungus3_archive_02_boss" };

        [GameIndexFact]
        public void The_boss_sleeps_until_the_arena_starts_the_battle()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Mega Jellyfish", "Mega Jellyfish");
            Assert.NotNull(states);
            Assert.Equal(new[] { "BATTLE START" }, states["Sleep"]);
        }

        [GameIndexFact]
        public void Quirrel_opens_the_shell_and_the_boss_closes_it_again()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Mega Jellyfish", "Mega Jellyfish");
            Assert.NotNull(states);
            // Quirrel's arrival leads to the strike, the strike to the open window and the window back to the shell.
            Assert.Contains("ATTACK", states["Q Arrive"]);
            Assert.Contains("FINISHED", states["Slash"]);
            Assert.Contains("FINISHED", states["Wounded"]);
            Assert.Contains("FINISHED", states["Recover"]);
            Assert.Contains("QUIRREL", states["Idle"]);
        }

        [GameIndexFact]
        public void Only_the_window_between_the_strike_and_the_recovery_takes_hits()
        {
            Assert.True(GameIndex.Current.StateActions != null, "The game index has no state actions; regenerate it with fsmindice.py.");
            string[] Shell(string state) => (GameIndex.Current.Actions(Scenes, "Mega Jellyfish", "Mega Jellyfish", state) ?? new System.Collections.Generic.List<string>())
                .Where(action => action.StartsWith("SetInvincible ")).ToArray();
            Assert.Equal(new[] { "SetInvincible Invincible=false" }, Shell("Slash"));
            Assert.Equal(new[] { "SetInvincible Invincible=true" }, Shell("Recover"));
            // No other state of the boss opens or closes the shell, so the window is the only time hits land.
            var states = GameIndex.Current.Fsm(Scenes, "Mega Jellyfish", "Mega Jellyfish");
            Assert.All(states.Keys.Where(state => state != "Slash" && state != "Recover"), state => Assert.Empty(Shell(state)));
        }

        [GameIndexFact]
        public void The_arena_starts_on_entry_and_ends_on_the_boss_death()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Battle Scene", "Control");
            Assert.NotNull(states);
            Assert.Contains("ENTER", states["Idle"]);
            // A won fight opens the room without a battle on later visits.
            Assert.Contains("ACTIVATE", states["Idle"]);
            Assert.Contains("BOSS DEATH", states["Start"]);
            Assert.True(states.ContainsKey("End"));
        }

        [GameIndexFact]
        public void The_entrance_gate_closes_with_the_battle()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Battle Gate Archives (2)", "BG Control");
            Assert.NotNull(states);
            Assert.Contains("BG CLOSE", states["Init"]);
        }
    }
}
