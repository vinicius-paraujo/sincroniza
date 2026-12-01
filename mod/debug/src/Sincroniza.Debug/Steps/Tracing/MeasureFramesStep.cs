using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>Counts the frames this copy draws over a window, to tell a room that slows the game from one that does not.</summary>
public sealed class MeasureFramesStep : IStep
{
    private readonly float _seconds;
    private float _startedAt = -1f;
    private int _startFrame;

    public MeasureFramesStep(float seconds) { _seconds = seconds; }

    public string Description => $"count frames for {_seconds} s";

    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        float now = Time.unscaledTime;
        if (_startedAt < 0f)
        {
            _startedAt = now;
            _startFrame = Time.frameCount;
        }
        if (now - _startedAt < _seconds) return StepResult.Waiting("counting frames");
        return StepResult.Succeeded($"{(Time.frameCount - _startFrame) / (now - _startedAt):F1} frames/s in {Game.Scene}");
    }
}
