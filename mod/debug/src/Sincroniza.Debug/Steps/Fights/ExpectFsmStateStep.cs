using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>Waits until an object's machine reaches one of the given states, as this copy runs it.</summary>
public sealed class ExpectFsmStateStep : IStep
{
    private readonly string _object;
    private readonly string _fsm;
    private readonly IReadOnlyCollection<string> _states;

    public ExpectFsmStateStep(string obj, string fsm, IReadOnlyCollection<string> states)
    {
        _object = obj; _fsm = fsm; _states = states;
    }

    public string Description => $"expect {_object} / {_fsm} in {string.Join(", ", _states)}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        PlayMakerFSM fsm = Object.FindObjectsOfType<PlayMakerFSM>()
            .FirstOrDefault(machine => machine.gameObject.name == _object && machine.FsmName == _fsm);
        if (fsm == null) return StepResult.Waiting($"waiting for {_object} / {_fsm}");
        // A machine that is switched off has no state yet; "off" names it among the states.
        string state = fsm.enabled && !string.IsNullOrEmpty(fsm.ActiveStateName) ? fsm.ActiveStateName : "off";
        return _states.Contains(state)
            ? StepResult.Succeeded($"state {state}")
            : StepResult.Waiting($"state {state}");
    }
}
