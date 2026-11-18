using System.Collections.Generic;
using Xunit;

namespace Sincroniza.GameFiles.Tests;

/// <summary>
/// The Soul Master fight runs in two bosses: the first wakes when a knight reaches the room, and the second takes
/// over once a knight that took the false orb falls below the broken floor. Sincroniza holds the wake and follows
/// that hand-over, so it relies on these pieces being the ones known.
/// </summary>
public class SoulMasterMatchGameTests
{
    private static readonly string[] Scenes = { "Ruins1_24", "Ruins1_24_boss" };

    [GameIndexFact]
    public void The_first_boss_sleeps_until_it_is_woken()
    {
        Dictionary<string, List<string>> states = GameIndex.Current.Fsm(Scenes, "Mage Lord", "Mage Lord");
        Assert.NotNull(states);
        Assert.Contains("WAKE", states["Sleep"]);
        // A knight who met the boss before skips the introduction, and both ways go through the same entry.
        Assert.Contains("REFIGHT", states["Encountered?"]);
        Assert.True(states.ContainsKey("Set Entry Point"));
    }

    [GameIndexFact]
    public void The_false_orb_hands_the_fight_to_the_second_boss()
    {
        Dictionary<string, List<string>> orb = GameIndex.Current.Fsm(Scenes, "Quake Fake", "Quake Fake");
        Assert.NotNull(orb);
        Assert.Contains("GOT", orb["Idle"]);
        Dictionary<string, List<string>> cutscene = GameIndex.Current.Fsm(Scenes, "Knight Get Quake Fake", "Get Quake");
        Assert.NotNull(cutscene);
        Assert.True(cutscene.ContainsKey("Break"));
        Assert.True(cutscene.ContainsKey("Event"));
        Dictionary<string, List<string>> second = GameIndex.Current.Fsm(Scenes, "Mage Lord Phase2", "Mage Lord 2");
        Assert.NotNull(second);
        Assert.Contains("PHASE 2", second["Init"]);
    }

    [GameIndexFact]
    public void Both_gates_of_the_room_close_the_arena()
    {
        foreach (string gate in new[] { "Battle Gate", "Battle Gate (1)" })
        {
            Dictionary<string, List<string>> states = GameIndex.Current.Fsm(Scenes, gate, "BG Control");
            Assert.True(states != null, gate);
            Assert.Contains("BG CLOSE", states["Opened"]);
        }
    }
}
