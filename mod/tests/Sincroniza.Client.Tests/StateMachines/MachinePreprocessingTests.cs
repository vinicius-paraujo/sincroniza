using System;
using System.IO;
using System.Linq;
using HutongGames.PlayMaker;
using Sincroniza.Client.StateMachines;
using Xunit;

namespace Sincroniza.Client.Tests.StateMachines;

public class MachinePreprocessingTests
{
    private const string Helper = "MachinePreprocessing.cs";

    // Preprocessing a started machine made from a template replaces it with a copy that never starts, which leaves
    // enemies such as the Vengefly standing still. Every preprocessing goes through the one place that avoids it.
    [Fact]
    public void Only_the_helper_preprocesses_a_machine_through_the_component()
    {
        string source = ClientSourceFolder();

        var offenders = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Contains("obj"))
            .Where(file => Path.GetFileName(file) != Helper)
            .Where(file => File.ReadAllText(file).Contains(".Preprocess()"))
            .Select(file => file.Substring(source.Length))
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void A_started_machine_made_from_a_template_keeps_its_state()
    {
        var fsm = new PlayMakerFSM(new UnityEngine.GameObject("Buzzer"), "chaser") { FsmTemplate = new FsmTemplate() };
        var initiate = new FsmState(fsm.Fsm) { Name = "Initiate" };
        fsm.Fsm.States = new[] { initiate };
        fsm.Fsm.ActiveState = initiate;
        HutongGames.PlayMaker.Fsm running = fsm.Fsm;

        MachinePreprocessing.EnsurePreprocessed(fsm);

        Assert.Same(running, fsm.Fsm);
        Assert.Equal("Initiate", fsm.ActiveStateName);
        Assert.True(fsm.Fsm.Preprocessed);
    }

    [Fact]
    public void A_machine_without_a_template_is_preprocessed_by_its_component()
    {
        var fsm = new PlayMakerFSM(new UnityEngine.GameObject("Crawler"), "Crawler");

        MachinePreprocessing.EnsurePreprocessed(fsm);

        Assert.True(fsm.Fsm.Preprocessed);
    }

    private static string ClientSourceFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            string candidate = Path.Combine(folder.FullName, "src", "Sincroniza.Client");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("The source folder of Sincroniza.Client was not found above the tests.");
    }
}
