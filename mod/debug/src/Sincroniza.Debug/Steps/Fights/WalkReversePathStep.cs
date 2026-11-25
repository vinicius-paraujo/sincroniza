using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Spectating;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Walks into a fight the way a player recorded walking out of it: the knight starts where the recorded exit path
/// ends and walks it backwards into the arena. The knight moves with the game's own movement and jump, so the arena loads, its triggers react
/// and the wait counts the knight as it does for a player arriving. A drop on the way out is climbed with a jump on
/// the way in; a path that cannot be walked back stalls and fails instead of being placed through.
/// </summary>
public sealed class WalkReversePathStep : IStep
{
    private const float Reach = 0.5f;
    private const float Climb = 1f;
    private const float StallSeconds = 5f;

    private readonly string _fight;
    private readonly bool _toArea;
    private List<RetreatPoint> _path;
    private VirtualPad _pad;
    private bool _placed;
    private int _index = -1;
    private int _bestIndex;
    private float _sinceProgress;

    /// <param name="toArea">Stop once inside the fight's area, as a survey does; otherwise walk until the wait counts the knight.</param>
    public WalkReversePathStep(string fight, bool toArea) { _fight = fight; _toArea = toArea; }

    public string Description => $"walk the exit path of {_fight} backwards " + (_toArea ? "into its area" : "until the wait counts the knight");

    public void Start()
    {
        BossFight fight = FightRoom.Fight(_fight);
        List<RetreatPoint> recorded = fight?.WaitGate?.PathFor(RetreatSide.Single);
        _path = recorded == null ? null : Enumerable.Reverse(recorded).ToList();
    }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (_path == null || _path.Count == 0) return StepResult.Failed($"{_fight} has no recorded exit path");
        if (hero == null || _pad == null && !Game.InControl) return StepResult.Waiting(Game.Describe());
        Vector2 at = hero.transform.position;
        if (Arrived(at)) return Stop(StepResult.Succeeded($"arrived at {at} after point {_index} of {_path.Count}"));
        if (!_placed)
        {
            StartAtEnd(hero);
            return StepResult.Waiting("placed at the exit end of the path");
        }
        if (_pad == null)
        {
            if (!hero.cState.onGround) return StepResult.Waiting($"landing at {at}");
            _index = 0;
            _pad = new VirtualPad(Direction);
        }
        Advance(hero, at);
        if (_index >= _path.Count) return Stop(StepResult.Failed($"walked the whole path back without arriving; knight at {at}"));
        _pad.Update(hero);
        if (_index > _bestIndex) { _bestIndex = _index; _sinceProgress = 0f; }
        else if ((_sinceProgress += Time.unscaledDeltaTime) >= StallSeconds)
            return Stop(StepResult.Failed($"stalled at {at} before point {_index} at ({_path[_index].X}, {_path[_index].Y})"));
        return StepResult.Waiting($"point {_index} of {_path.Count}, knight at {at}");
    }

    private bool Arrived(Vector2 at)
    {
        if (_toArea)
        {
            Rect? area = FightRoom.Area(FightRoom.Fight(_fight));
            return area != null && FightRoom.Inside(area.Value, at);
        }
        Sincroniza.Protocol.FightStatePacket state = Object.FindObjectOfType<SpectatorClient>()?.Fight;
        // The host is held where it arrives; the last knight to arrive releases the fight instead.
        return BarrierProbe.Client.WaitingAt == _fight || state?.FightId == _fight && state.Active;
    }

    private void Advance(HeroController hero, Vector2 at)
    {
        while (_index < _path.Count)
        {
            RetreatPoint point = _path[_index];
            bool above = point.Y - at.y > Climb;
            if (Mathf.Abs(point.X - at.x) > Reach || above && !hero.cState.onGround) break;
            if (above)
            {
                // Where the way out dropped, the way in climbs back with the game's own jump.
                _pad.Jump(hero);
                break;
            }
            _index++;
        }
    }

    private float Direction(HeroController hero)
    {
        if (_index < 0 || _index >= _path.Count) return 0f;
        float x = hero.transform.position.x;
        // Below a ledge the way out dropped straight from, the points ahead share the knight's x; the jump is aimed
        // at the first one past them, so it carries the knight onto the ledge instead of straight up and back.
        for (int i = _index; i < _path.Count; i++)
        {
            float distance = _path[i].X - x;
            if (Mathf.Abs(distance) > Reach) return Mathf.Sign(distance);
            if (_path[i].Y - hero.transform.position.y <= Climb) return 0f;
        }
        return 0f;
    }

    /// <summary>
    /// Puts the knight where the recorded way out ends. That point was walked by a player, and what lies between it
    /// and a door, such as an elevator, is not part of the recording.
    /// </summary>
    private void StartAtEnd(HeroController hero)
    {
        RetreatPoint end = _path[0];
        hero.transform.position = new Vector3(end.X, end.Y, hero.transform.position.z);
        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
        if (body != null) body.velocity = Vector2.zero;
        // Moved by hand, the knight still believes it stands where it was and would float instead of falling.
        hero.cState.onGround = false;
        hero.AffectedByGravity(true);
        _placed = true;
    }

    private StepResult Stop(StepResult result)
    {
        _pad?.Dispose();
        _pad = null;
        return result;
    }
}
