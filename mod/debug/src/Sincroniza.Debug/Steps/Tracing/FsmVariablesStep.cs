using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

// Reports the active state and the integer, boolean and float variables of every machine of that name on objects
// whose name starts with the given one, such as an arena's count of enemies left or the angles a turret aims within.
// An enemy is reported for its original and its replica alike, so each line says whether its object is active.
public sealed class FsmVariablesStep : IStep
{
    private readonly string _object, _fsm;
    public FsmVariablesStep(string obj, string fsm) { _object = obj; _fsm = fsm; }
    public string Description => $"variables of {_object} / {_fsm}";
    public void Start() { }
    public StepResult Poll()
    {
        var machines = Resources.FindObjectsOfTypeAll<PlayMakerFSM>()
            .Where(f => f.gameObject.name.StartsWith(_object) && f.FsmName == _fsm && f.gameObject.scene.IsValid())
            .OrderBy(f => f.gameObject.name)
            .ToList();
        if (machines.Count == 0) return StepResult.Failed($"no {_fsm} on {_object}");
        IEnumerable<string> lines = machines.Select(Describe);
        return StepResult.Succeeded(string.Join(" | ", lines.ToArray()));
    }
    private static string Describe(PlayMakerFSM machine)
    {
        string ints = string.Join(", ", machine.FsmVariables.IntVariables.Select(v => $"{v.Name}={v.Value}").ToArray());
        string bools = string.Join(", ", machine.FsmVariables.BoolVariables.Select(v => $"{v.Name}={v.Value}").ToArray());
        string floats = string.Join(", ", machine.FsmVariables.FloatVariables.Select(v => $"{v.Name}={v.Value:0.#}").ToArray());
        Vector3 position = machine.transform.position;
        return $"{machine.gameObject.name} at {position.x:0.#},{position.y:0.#} rot {machine.transform.eulerAngles.z:0}: state {machine.ActiveStateName}, "
            + $"active {machine.gameObject.activeInHierarchy}; ints {ints}; bools {bools}; floats {floats}";
    }
}
