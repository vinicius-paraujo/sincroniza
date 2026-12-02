using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Walks out of the room the way a player does, with the game's own movement, until the next room has finished
/// loading. Leaving through a gate, rather than loading another scene, keeps the native exit path under test.
/// </summary>
public sealed class LeaveRoomStep : IStep
{
    private readonly string _direction;
    private readonly float _seconds;
    private VirtualPad _pad;
    private string _room;
    private float _started;

    public LeaveRoomStep(string direction, float seconds) { _direction = direction; _seconds = seconds; }

    public string Description => $"walk {_direction} out of the room";

    public void Start()
    {
        _room = Game.Scene;
        _started = UnityEngine.Time.unscaledTime;
        _pad = new VirtualPad(_ => _direction == "left" ? -1f : 1f);
    }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (Game.InGame && Game.Scene != _room && hero != null && !hero.cState.transitioning && hero.acceptingInput)
            return Stop(StepResult.Succeeded($"left {_room} for {Game.Scene}"));
        if (Game.InGame && Game.Scene == _room && hero != null) _pad?.Update(hero);
        if (UnityEngine.Time.unscaledTime - _started > _seconds)
            return Stop(StepResult.Failed($"still in {Game.Describe()} after {_seconds} s"));
        return StepResult.Waiting(Game.Describe());
    }

    private StepResult Stop(StepResult result)
    {
        _pad?.Dispose();
        _pad = null;
        return result;
    }
}
