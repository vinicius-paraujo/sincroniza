using System;
using System.Globalization;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Walks a route of horizontal waypoints with the game's own movement, jumping over small obstacles and dropping
/// off ledges on the way. A room with several levels is crossed by listing the x of each ledge. A knight that
/// stops making progress proves nothing about the scenario, so the result is inconclusive.
/// </summary>
public sealed class GoToStep : IStep, IDisposable
{
    private const float Reach = 0.5f;
    private const float StuckSeconds = 6f;
    private const float Progress = 0.5f;

    private readonly float[] _route;
    private readonly float? _minY;
    private readonly string _untilWait;
    private VirtualPad _pad;
    private int _next;
    private float _progressAt, _closest;

    /// <param name="untilWait">The fight whose wait ends the walk as soon as it holds the knight, which protects it on
    /// arrival; a route into an arena ends there rather than at its last point.</param>
    public GoToStep(string route, float? minY, string untilWait = null)
    {
        _untilWait = untilWait;
        _route = route.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        _minY = minY;
    }

    public string Description => $"walk the route {string.Join(", ", _route.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray())}";

    public void Start()
    {
        _progressAt = Time.unscaledTime;
        _closest = float.MaxValue;
        _pad = new VirtualPad(Direction);
    }

    private float Offset(HeroController knight) => _route[_next] - knight.transform.position.x;

    private float Direction(HeroController knight)
    {
        if (_next >= _route.Length) return 0f;
        return Mathf.Abs(Offset(knight)) <= Reach ? 0f : Mathf.Sign(Offset(knight));
    }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        // Only the fight's own wait counts: the knight is also invincible while it crosses a door.
        if (_untilWait != null && hero != null && BarrierProbe.Client?.WaitingAt == _untilWait)
        {
            return StepResult.Succeeded($"held by the wait at {hero.transform.position}");
        }
        if (hero == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
        var position = (Vector2)hero.transform.position;
        if (Mathf.Abs(Offset(hero)) <= Reach && hero.cState.onGround)
        {
            _next++;
            _closest = float.MaxValue;
            _progressAt = Time.unscaledTime;
            if (_next >= _route.Length)
            {
                return _minY == null || position.y >= _minY
                    ? StepResult.Succeeded($"arrived at {position}")
                    : StepResult.Inconclusive($"arrived on the wrong level at {position}");
            }
        }

        _pad.Update(hero);
        float distance = Mathf.Abs(Offset(hero));
        if (distance < _closest - Progress)
        {
            _closest = distance;
            _progressAt = Time.unscaledTime;
        }

        if (Time.unscaledTime - _progressAt > StuckSeconds)
            return StepResult.Inconclusive($"stuck at {position} on the way to x {_route[_next]}");
        return StepResult.Waiting($"at {position}, heading to x {_route[_next]}");
    }

    public void Dispose() { _pad?.Dispose(); _pad = null; }
}

/// <summary>Puts the knight in a state play cannot reach, so scenarios can prove the guard reports it.</summary>
public sealed class BreakPhysicsStep : IStep
{
    private readonly string _kind;

    public BreakPhysicsStep(string kind) { _kind = kind; }

    public string Description => $"break the physics of the knight: {_kind}";

    public void Start()
    {
        HeroController hero = HeroController.instance;
        Vector3 position = hero.transform.position;
        if (_kind == "kinematic")
        {
            hero.GetComponent<Rigidbody2D>().isKinematic = true;
        }
        else if (_kind == "teleport")
        {
            hero.transform.position = position + new Vector3(8f, 0f);
        }
        else if (_kind == "terrain")
        {
            hero.transform.position = position + new Vector3(0f, -0.6f);
        }
        else
        {
            throw new ScenarioException($"Unknown physics break {_kind}.");
        }
    }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        Bounds body = hero.GetComponent<Collider2D>().bounds;
        return StepResult.Succeeded($"knight at {hero.transform.position}, body {body}, collider {hero.GetComponent<Collider2D>().GetType().Name}");
    }
}
