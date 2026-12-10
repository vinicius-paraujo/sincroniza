using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Lists the machines made from a template on the room's enemies and counts those that run without a state.
/// </summary>
/// <remarks>
/// A started template machine that is replaced by a fresh copy stays switched on without ever entering a state, and
/// its enemy stands still. A machine the game switched off itself is not counted as stuck.
/// </remarks>
public sealed class SurveyTemplateMachinesStep : IStep
{
    private readonly string _file;

    public SurveyTemplateMachinesStep(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "template-machines.txt");
    }

    public string Description => "survey the template machines of the room's enemies";

    public void Start()
    {
    }

    public StepResult Poll()
    {
        var machines = Object.FindObjectsOfType<PlayMakerFSM>()
            .Where(fsm => fsm.FsmTemplate != null && fsm.GetComponent<HealthManager>() != null)
            .OrderBy(fsm => fsm.gameObject.name, StringComparer.Ordinal)
            .ThenBy(fsm => fsm.FsmName, StringComparer.Ordinal)
            .ToList();
        var stuck = machines.Where(fsm => fsm.enabled && string.IsNullOrEmpty(fsm.ActiveStateName)).ToList();

        var lines = machines.Select(fsm => string.Format(CultureInfo.InvariantCulture, "{0} {1} / {2}: state '{3}', enabled {4}{5}",
            Game.Scene, fsm.gameObject.name, fsm.FsmName, fsm.ActiveStateName, fsm.enabled,
            stuck.Contains(fsm) ? " STUCK" : "")).ToList();
        lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1} template machines, {2} stuck", Game.Scene, machines.Count, stuck.Count));
        File.AppendAllLines(_file, lines);

        return StepResult.Succeeded($"{machines.Count} template machines, {stuck.Count} stuck");
    }
}
