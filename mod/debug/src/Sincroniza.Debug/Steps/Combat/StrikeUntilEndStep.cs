using System.Linq;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Lands hits on the listed bodies until the fight ends. A boss with several bodies changes phase through its
/// hits, not its health, so one lethal blow would leave its armour standing.
/// </summary>
/// <remarks>
/// With <c>fsm</c>, the step plays as a player does: invincible bodies are left alone. With <c>resumeAfter</c> as
/// well, once the first body gets up after falling no hit lands until the boss's control machine has passed through
/// one of the listed states. The False Knight only ends its fight through its slam.
/// </remarks>
public sealed class StrikeUntilEndStep : IStep
{
    private const float Interval = 0.4f;
    private const int Damage = 40;
    private readonly string[] _bodies;
    private readonly string _fsm;
    private readonly string[] _resumeAfter;
    private float _last;
    private int _hits;
    private bool _wasDown, _waiting, _attacking;
    // The boss's states in the order it went through them, the reference a fight under handovers is compared with.
    private readonly System.Collections.Generic.List<string> _states = new System.Collections.Generic.List<string>();

    private readonly float _forSeconds;
    private float _began = -1f;

    /// <param name="forSeconds">When above zero, strikes only this long and then succeeds, to look at the room after.</param>
    public StrikeUntilEndStep(string bodies, string fsm = null, string resumeAfter = null, float forSeconds = 0f)
    {
        _forSeconds = forSeconds;
        _bodies = List(bodies);
        _fsm = string.IsNullOrEmpty(fsm) ? null : fsm;
        _resumeAfter = string.IsNullOrEmpty(resumeAfter) ? new string[0] : List(resumeAfter);
    }

    private static string[] List(string text) => text.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0).ToArray();

    public string Description => $"strike {string.Join(", ", _bodies)} until the fight ends";

    public void Start() { }

    public StepResult Poll()
    {
        if (_began < 0f) _began = Time.unscaledTime;
        Record();
        // A timed strike also works outside a session, to compare a room with the game alone.
        if (_forSeconds > 0f && Time.unscaledTime - _began >= _forSeconds) return StepResult.Succeeded($"{_hits} hits in {_forSeconds} s");
        if (_forSeconds <= 0f && Object.FindObjectOfType<SpectatorClient>()?.Fight?.Active != true) return StepResult.Succeeded($"fight ended after {_hits} hits in {Time.unscaledTime - _began:F0} s{States()}");
        if (Time.unscaledTime - _last < Interval) return StepResult.Waiting($"{_hits} hits; " + string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(b => Listed(b.gameObject.name.Replace("(Clone)", ""))).Select(b => $"{b.gameObject.name} hp {b.hp} dead {b.isDead} invincible {b.IsInvincible}")));
        _last = Time.unscaledTime;
        if (_fsm != null && Holding()) return StepResult.Waiting($"{_hits} hits; waiting for the boss to attack after getting up");
        GameObject hero = HeroController.instance.gameObject;
        foreach (HealthManager body in Object.FindObjectsOfType<HealthManager>())
        {
            string name = body.gameObject.name.Replace("(Clone)", "");
            if (body.isDead || !Listed(name)) continue;
            // A player only reaches what is on screen. An arena's later waves are enemies already in the room,
            // asleep out of sight; killing them early leaves the wave waiting for enemies that are gone.
            if (_bodies.Contains("*") && !OnScreen(body)) continue;
            // A nail only lands on an enabled collider. Enemies that wait to spawn, such as the Garden Zombie
            // buried in its Spawn Idle state, turn theirs off; a hit there kills a later wave before it starts.
            if (!body.GetComponents<Collider2D>().Any(collider => collider.enabled)) continue;
            // Nor through a wall: the nail reaches only what has no terrain between the knight and it.
            if (Walled(hero, body)) continue;
            if (_fsm != null && body.IsInvincible) continue;
            body.Hit(new HitInstance
            {
                Source = hero,
                AttackType = AttackTypes.Nail,
                DamageDealt = Damage,
                Multiplier = 1f,
                MagnitudeMultiplier = 1f,
                Direction = 0f,
                IgnoreInvulnerable = _fsm == null,
            });
            _hits++;
        }

        return StepResult.Waiting($"{_hits} hits; " + string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(b => Listed(b.gameObject.name.Replace("(Clone)", ""))).Select(b => $"{b.gameObject.name} hp {b.hp} dead {b.isDead} invincible {b.IsInvincible}")));
    }

    private static bool Walled(GameObject hero, HealthManager body)
    {
        Collider2D target = body.GetComponents<Collider2D>().FirstOrDefault(collider => collider.enabled);
        Vector2 to = target != null ? (Vector2)target.bounds.center : (Vector2)body.transform.position;
        return Physics2D.Linecast(hero.transform.position, to, LayerMask.GetMask("Terrain")).collider != null;
    }

    private static bool OnScreen(HealthManager body)
    {
        Renderer renderer = body.GetComponent<Renderer>();
        Camera camera = GameCameras.instance?.mainCamera;
        if (renderer == null || camera == null) return false;
        Vector3 view = camera.WorldToViewportPoint(renderer.bounds.center);
        return view.z > 0f && view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f;
    }

    // "*" stands for every enemy on screen, for arenas whose waves have no single boss.
    private bool Listed(string name) => _bodies.Contains(name) || _bodies.Contains("*");

    private void Record()
    {
        if (_fsm == null) return;
        HealthManager first = Object.FindObjectsOfType<HealthManager>().FirstOrDefault(b => b.gameObject.name.Replace("(Clone)", "") == _bodies[0]);
        string state = first?.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == _fsm)?.ActiveStateName;
        if (state != null && (_states.Count == 0 || _states[_states.Count - 1] != state)) _states.Add(state);
    }

    private string States() => _states.Count == 0 ? "" : $"; {_fsm}: {string.Join(" > ", _states.ToArray())}";

    private bool Holding()
    {
        if (_resumeAfter.Length == 0) return false;
        HealthManager first = Object.FindObjectsOfType<HealthManager>().FirstOrDefault(b => b.gameObject.name.Replace("(Clone)", "") == _bodies[0]);
        if (first == null) return false;
        // Getting up is the first body turning vulnerable again after it fell.
        if (_wasDown && !first.IsInvincible) _waiting = true;
        _wasDown = first.IsInvincible;
        if (!_waiting) return false;
        string state = first.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == _fsm)?.ActiveStateName;
        bool attacking = state != null && _resumeAfter.Contains(state);
        if (_attacking && !attacking) _waiting = false;
        _attacking = attacking;
        return _waiting;
    }
}
