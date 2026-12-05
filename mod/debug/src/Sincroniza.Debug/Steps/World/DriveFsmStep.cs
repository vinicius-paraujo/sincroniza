using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Puts a state machine of the room in a given state, as if the player had led it there: its object is shown when
/// hidden, as a shop's list is once opened, and the variables the dialogs would have set are written first. Used to
/// reach the transitions the mod holds behind a dialog the scenarios cannot answer.
/// </summary>
public sealed class DriveFsmStep : IStep
{
    private readonly string _object;
    private readonly string _fsm;
    private readonly string _state;
    private readonly string _variables;

    // A machine just shown prepares the mod's holds as it starts, so a held state may appear a frame later.
    /// <param name="variables">Assignments such as "PD Bool Name=slySimpleKey;Ore Decrement=-2"; ints are told by their value.</param>
    public DriveFsmStep(string obj, string fsm, string state, string variables)
    {
        _object = obj; _fsm = fsm; _state = state; _variables = variables;
    }

    public string Description => $"drive {_object} / {_fsm} to {_state}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        PlayMakerFSM fsm = Object.FindObjectsOfType<PlayMakerFSM>(true)
            .Where(machine => machine.gameObject.name == _object && machine.FsmName == _fsm && machine.gameObject.scene.name == Game.Scene)
            .OrderByDescending(machine => machine.gameObject.activeInHierarchy)
            .FirstOrDefault();
        if (fsm == null) return StepResult.Waiting($"waiting for {_object} / {_fsm}");
        for (Transform part = fsm.transform; part != null; part = part.parent) part.gameObject.SetActive(true);
        if (!fsm.Fsm.Preprocessed) fsm.Preprocess();
        if (fsm.Fsm.GetState(_state) == null)
            return StepResult.Waiting($"{_object} / {_fsm} has no state {_state} yet; states: {string.Join(", ", fsm.FsmStates.Select(s => s.Name))}");
        foreach (string assignment in (_variables ?? "").Split(';').Where(a => a.Contains("=")))
        {
            string name = assignment.Substring(0, assignment.IndexOf('=')).Trim();
            string value = assignment.Substring(assignment.IndexOf('=') + 1).Trim();
            if (int.TryParse(value, out int number) && fsm.FsmVariables.FindFsmInt(name) is { } integer) integer.Value = number;
            else if (fsm.FsmVariables.FindFsmString(name) is { } text) text.Value = value;
            else return StepResult.Failed($"{_object} / {_fsm} has no variable {name}");
        }
        fsm.SetState(_state);
        return StepResult.Succeeded($"state {fsm.ActiveStateName}");
    }
}
