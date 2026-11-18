using System.Collections.Generic;
using Xunit;

namespace Sincroniza.GameFiles.Tests;

public class BenchEntryFlowsMatchGameTests
{
    [GameIndexTheory]
    [InlineData("Crossroads_04")]
    [InlineData("Fungus3_40")]
    public void Bench_respawn_can_be_held_after_native_placement(string scene)
    {
        Dictionary<string, List<string>> states = GameIndex.Current.Fsm(new[] { scene }, "RestBench", "Bench Control");
        Assert.NotNull(states);
        Assert.Contains("FINISHED", states["Kinemetise"]);
        Assert.Contains("Start Rest", states.Keys);
        Assert.Contains("Init Resting", states.Keys);
        Assert.Contains("Init Resting 2", states.Keys);
    }
}
