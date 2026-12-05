using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>Waits until a boolean variable of an object's machine has the given value, as this copy runs it.</summary>
public sealed class ExpectFsmBoolStep : IStep
{
    private readonly string _object, _fsm, _variable;
    private readonly bool _value;
    public ExpectFsmBoolStep(string obj, string fsm, string variable, bool value) { _object = obj; _fsm = fsm; _variable = variable; _value = value; }
    public string Description => $"expect {_object} / {_fsm} variable {_variable} = {_value}";
    public void Start() { }

    public StepResult Poll()
    {
        PlayMakerFSM fsm = Object.FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(m => m.gameObject.name == _object && m.FsmName == _fsm);
        if (fsm == null) return StepResult.Waiting($"waiting for {_object} / {_fsm}");
        bool? value = fsm.FsmVariables.FindFsmBool(_variable)?.Value;
        return value == _value ? StepResult.Succeeded($"{_variable} = {value}") : StepResult.Waiting($"{_variable} = {value?.ToString() ?? "missing"}");
    }
}
