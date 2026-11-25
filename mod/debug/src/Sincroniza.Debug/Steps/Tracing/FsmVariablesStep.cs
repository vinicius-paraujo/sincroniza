using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

// Reports a machine's active state and its integer and boolean variables, such as an arena's count of enemies left.
public sealed class FsmVariablesStep : IStep
{
    private readonly string _object, _fsm;
    public FsmVariablesStep(string obj, string fsm) { _object = obj; _fsm = fsm; }
    public string Description => $"variables of {_object} / {_fsm}";
    public void Start() { }
    public StepResult Poll()
    {
        PlayMakerFSM machine = Resources.FindObjectsOfTypeAll<PlayMakerFSM>()
            .FirstOrDefault(f => f.gameObject.name == _object && f.FsmName == _fsm && f.gameObject.scene.IsValid());
        if (machine == null) return StepResult.Failed($"no {_fsm} on {_object}");
        string ints = string.Join(", ", machine.FsmVariables.IntVariables.Select(v => $"{v.Name}={v.Value}").ToArray());
        string bools = string.Join(", ", machine.FsmVariables.BoolVariables.Select(v => $"{v.Name}={v.Value}").ToArray());
        return StepResult.Succeeded($"state {machine.ActiveStateName}, active {machine.gameObject.activeInHierarchy}; ints {ints}; bools {bools}");
    }
}
