using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Waits until an item source has left this copy's room: its object is destroyed, or renamed as the grub jar does
/// once freed. It checks only that the item is no longer there; the counters say whether this copy also took it.
/// </summary>
public sealed class ExpectItemGoneStep : IStep
{
    private readonly string _object;
    private readonly string _finalState;
    /// <param name="finalState">A state in which the game leaves a taken item in place, hidden, as a shiny's Finish.</param>
    public ExpectItemGoneStep(string obj, string finalState = null) { _object = obj; _finalState = finalState; }
    public string Description => $"expect the item {_object} to leave the room";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        PlayMakerFSM fsm = Object.FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(m => m.gameObject.name == _object
            && (_finalState == null || m.Fsm.GetState(_finalState) != null));
        if (fsm != null && _finalState != null && fsm.ActiveStateName == _finalState)
            return StepResult.Succeeded($"{_object} taken here, left in {_finalState}");
        return fsm == null
            ? StepResult.Succeeded($"{_object} is gone from {Game.Scene}")
            : StepResult.Waiting($"{_object} still in {fsm.FsmName} state {fsm.ActiveStateName}");
    }
}

/// <summary>Requires the knight to accept input and keep its control for one second, as after an inspection ends.</summary>
public sealed class ExpectHeroControlStep : IStep
{
    private float _since;
    public string Description => "expect the knight to have its control back";
    public void Start() { _since = Time.unscaledTime; }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        bool free = hero != null && hero.acceptingInput && !hero.controlReqlinquished;
        if (!free) _since = Time.unscaledTime;
        string state = hero == null ? "no knight" : $"acceptingInput {hero.acceptingInput}, relinquished {hero.controlReqlinquished}";
        return free && Time.unscaledTime - _since >= 1f ? StepResult.Succeeded(state) : StepResult.Waiting(state);
    }
}

/// <summary>
/// Checks this copy's own mod log, as copied by traceModLog, for a line containing the text, or for its absence.
/// It reads the copy's own file, so two copies on one computer cannot answer for each other.
/// </summary>
public sealed class ExpectModLogStep : IStep
{
    private readonly string _text;
    private readonly bool _absent;
    public ExpectModLogStep(string text, bool absent) { _text = text; _absent = absent; }
    public string Description => _absent ? $"expect no log line with \"{_text}\"" : $"expect a log line with \"{_text}\"";
    public void Start() { }

    public StepResult Poll()
    {
        string file = TraceModLogStep.CurrentFile;
        if (file == null) return StepResult.Failed("traceModLog must run before this check");
        string line;
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
            line = reader.ReadToEnd().Split('\n').FirstOrDefault(l => l.Contains(_text));
        if (_absent) return line == null ? StepResult.Succeeded("no such line") : StepResult.Failed("found: " + line.Trim());
        return line != null ? StepResult.Succeeded(line.Trim()) : StepResult.Waiting("no such line yet");
    }
}
