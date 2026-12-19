using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Hitboxes;

namespace Sincroniza.Debug.Steps;

/// <summary>Shows or hides the hitbox outlines, as the switch of the panel's Hitboxes tab does.</summary>
public sealed class ShowHitboxesStep : IStep
{
    private readonly bool _shown;

    public ShowHitboxesStep(bool shown) { _shown = shown; }

    public string Description => _shown ? "show hitboxes" : "hide hitboxes";
    public void Start() { }

    public StepResult Poll()
    {
        HitboxOverlay.Shown = _shown;
        return StepResult.Succeeded(Description);
    }
}

/// <summary>
/// Waits until the colours of the room match who is scene host on this copy: as host, every enemy entity in the
/// host colour; as guest, every one a replica; never one without a driver or shown twice.
/// </summary>
public sealed class ExpectHitboxesStep : IStep
{
    private readonly bool _host;

    public ExpectHitboxesStep(bool host) { _host = host; }

    public string Description => $"expect hitboxes as {(_host ? "scene host" : "guest")}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        HitboxOverlay.GatherNow();
        IReadOnlyDictionary<HitboxRole, int> counts = HitboxOverlay.Counts;
        int Count(HitboxRole role) => counts.TryGetValue(role, out int count) ? count : 0;
        string summary = string.Join(", ", counts.Select(pair => $"{pair.Key} {pair.Value}"));
        // Naming the broken entities tells a fault of the room from a fault of the drawing.
        if (_host) summary += $"; aims {HitboxOverlay.Aims.Count()}: " + string.Join(", ", HitboxOverlay.Aims);
        if (HitboxOverlay.BrokenEntities.Count > 0) summary += "; broken: " + string.Join(" | ", HitboxOverlay.BrokenEntities);
        HitboxRole own = _host ? HitboxRole.HostEntity : HitboxRole.Replica;
        HitboxRole other = _host ? HitboxRole.Replica : HitboxRole.HostEntity;
        HitboxRole knight = _host ? HitboxRole.HostKnight : HitboxRole.GuestKnight;
        bool ready = HitboxOverlay.SceneHost == _host && Count(knight) == 1 && Count(own) > 0
            && Count(other) == 0 && Count(HitboxRole.Broken) == 0;
        // A host change takes a moment to reach every entity, so a mismatch is waited out by the step timeout.
        return ready ? StepResult.Succeeded(summary) : StepResult.Waiting($"scene host {HitboxOverlay.SceneHost}: {summary}");
    }
}
