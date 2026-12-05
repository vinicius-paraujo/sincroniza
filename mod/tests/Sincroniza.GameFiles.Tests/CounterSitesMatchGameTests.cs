using System.Collections.Generic;
using Xunit;

namespace Sincroniza.GameFiles.Tests;

/// <summary>The states the shared counters hold, and the paths a refused spend takes, exist in the game.</summary>
public class CounterSitesMatchGameTests
{
    [GameIndexTheory]
    [InlineData("Town", "Shiny Item", "Shiny Control", "Trink 1,Trink 2,Trink 3,Trink 4,Simple Key,Egg,Ore,Notch")]
    [InlineData("Ruins1_05b", "UI List", "Confirm Control", "Notch Up,Increment Keys,Increment Eggs,Sell Item,Reset")]
    [InlineData("RestingGrounds_07", "Dream Moth", "Conversation Control", "Get Relic2,Get Relic4,Get Ore")]
    [InlineData("Town", "Jiji Door", "Conversation Control", "Activate,Box Up")]
    [InlineData("Ruins1_05b", "Waterways Machine", "Conversation Control", "Activate,Box Up")]
    [InlineData("Ruins2_04", "Inspect", "Conversation Control", "Open,Box Up")]
    [InlineData("Room_Jinn", "Jinn NPC", "Conversation Control", "Transaction,No Egg")]
    [InlineData("Room_Ouiji", "Jiji NPC", "Conversation Control", "Yes,No Eggs")]
    [InlineData("Room_nailsmith", "Nailsmith", "Conversation Control", "Take Ore,Not Enough 2,Not Enough 3,Not Enough 4")]
    public void Counter_states_exist(string scene, string obj, string fsm, string expected)
    {
        Dictionary<string, List<string>> states = GameIndex.Current.Fsm(new[] { scene }, obj, fsm);
        Assert.NotNull(states);
        foreach (string state in expected.Split(',')) Assert.Contains(state, states.Keys);
    }

    [GameIndexFact]
    public void A_shop_charges_after_telling_a_sale_from_a_purchase()
    {
        Dictionary<string, List<string>> states = GameIndex.Current.Fsm(new[] { "Ruins1_05b" }, "UI List", "Confirm Control");
        Assert.Contains("NO", states["Trinket?"]);
        Assert.Contains("YES", states["Trinket?"]);
    }
}
