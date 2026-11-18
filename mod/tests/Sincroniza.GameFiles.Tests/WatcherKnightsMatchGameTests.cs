using System.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// The Watcher Knights fight is left to the game's own sequence: the arena wakes each knight in turn and counts
    /// them down to its end. Sincroniza only holds the start, so it relies on that sequence being the one known.
    /// </summary>
    public class WatcherKnightsMatchGameTests
    {
        private static readonly string[] Scenes = { "Ruins2_03", "Ruins2_03_boss" };

        [GameIndexFact]
        public void Each_of_the_six_knights_rests_until_the_arena_wakes_it()
        {
            for (var i = 1; i <= 6; i++)
            {
                var states = GameIndex.Current.Fsm(Scenes, $"Black Knight {i}", "Black Knight");
                Assert.True(states != null, $"Black Knight {i}");
                Assert.Contains("WAKE", states["Rest"]);
            }
        }

        [GameIndexFact]
        public void The_arena_goes_through_the_six_knights_to_its_end()
        {
            var states = GameIndex.Current.Fsm(Scenes, "Battle Control", "Battle Control");
            Assert.NotNull(states);
            Assert.All(Enumerable.Range(1, 6), i => Assert.Contains("NEXT", states[$"Knight {i}"]));
            Assert.Contains("FINISHED", states["Music End"]);
            Assert.True(states.ContainsKey("End"));
            // The chandelier dropped on the third knight skips it; the lock keeps that for once the fight has begun.
            Assert.Contains("SKIP", states["Knight 3"]);
        }
    }
}
