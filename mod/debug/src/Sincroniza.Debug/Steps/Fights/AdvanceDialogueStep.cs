using System;
using InControl;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Reads an encounter's dialogue to its end as a player does: while the encounter shows text, the jump button is
/// tapped, and the game's own dialogue box turns the pages and finishes the conversation. The knight must stay
/// without control while any text is shown, since the encounter holds everyone still while it talks.
/// </summary>
public sealed class AdvanceDialogueStep : IStep, IDisposable
{
    private const float PressSeconds = 0.1f;
    private const float ReleaseSeconds = 0.4f;
    private static readonly ScenarioBinding s_binding = new();

    private readonly string _object, _fsm, _end;
    private int _pages;
    private string _seen;
    private bool _pressed;
    private float _changedAt;

    public AdvanceDialogueStep(string obj, string fsm, string end) { _object = obj; _fsm = fsm; _end = end; }

    public string Description => $"read the {_object} dialogue until {_end}, with the knight held while it talks";

    public void Start() { }

    public void Dispose() => Release();

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        PlayMakerFSM encounter = BarrierProbe.Machine(_object, _fsm);
        // The encounter switches itself off as the fight starts, which can happen between two polls: once its
        // dialogue was seen, its disappearance means it went on to the end.
        if (encounter == null || !encounter.gameObject.activeInHierarchy)
            return _seen == null ? StepResult.Waiting("waiting for the encounter") : Ended("switched off");
        string state = encounter.ActiveStateName;
        if (state == _end) return Ended("at " + state);
        if (state.StartsWith("Dialogue", StringComparison.Ordinal)) _seen = state;
        if (!state.StartsWith("Dialogue", StringComparison.Ordinal))
        {
            Release();
            return StepResult.Waiting("encounter at " + state);
        }
        if (HeroController.instance.acceptingInput) return StepResult.Failed("the knight has control while the dialogue is shown");
        Tap();
        return StepResult.Waiting($"dialogue at {state}, {_pages} presses");
    }

    private StepResult Ended(string how)
    {
        Release();
        return _seen != null ? StepResult.Succeeded($"{_pages} presses through the dialogue; encounter {how}")
            : StepResult.Failed($"encounter {how} without showing any dialogue");
    }

    /// <summary>A press then a release, so each page sees a fresh button press as it would from a player.</summary>
    private void Tap()
    {
        float held = Time.unscaledTime - _changedAt;
        if (_pressed && held >= PressSeconds) Release();
        else if (!_pressed && held >= ReleaseSeconds)
        {
            PlayerAction jump = InputHandler.Instance.inputActions.jump;
            if (!jump.HasBinding(s_binding)) jump.AddBinding(s_binding);
            _pressed = true;
            _pages++;
            _changedAt = Time.unscaledTime;
        }
    }

    private void Release()
    {
        InputHandler.Instance?.inputActions?.jump.RemoveBinding(s_binding);
        if (_pressed) _changedAt = Time.unscaledTime;
        _pressed = false;
    }
}
