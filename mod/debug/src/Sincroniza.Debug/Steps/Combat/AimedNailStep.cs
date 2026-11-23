using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Kills a boss with real nail swings, placing the knight beside it for each one. Bosses that burrow, charge or
/// teleport cannot be reached on foot by a script, and the position does not change the hit path under test.
/// </summary>
public sealed class AimedNailStep : IStep, IForcedStep
{
    private const float Gap = 0.5f;
    private const float Lure = 3f;
    private const float Interval = 0.45f;
    private const int MissLimit = 40;
    private readonly string _boss;
    private readonly bool _every;
    private float _lastAttack;
    private int _attacks;
    private int _misses;
    private float _floor = float.NaN;
    private int _lastHp = -1;
    private HealthManager _lastTarget;

    /// <param name="boss">The name of the object to kill.</param>
    /// <param name="every">
    /// Whether to kill every enemy of that name and its numbered copies, such as Gruz Mother's young "Fly" to "Fly 6",
    /// which an arena counts before its fight ends. They are fought one by one, the nearest first.
    /// </param>
    public AimedNailStep(string boss, bool every = false) { _boss = boss; _every = every; }

    public string Description => _every ? $"kill every {_boss} with aimed native nail swings"
        : $"kill {_boss} with aimed native nail swings";

    // The slash hitbox comes from the hero's animation, which needs control back after the scripted approach.
    public void Start()
    {
        HeroController hero = HeroController.instance;
        hero.RegainControl();
        hero.StartAnimationControl();
        hero.AffectedByGravity(false);
    }

    // A change of scene host leaves an inactive copy behind that can never be hit, so only active copies count.
    private HealthManager Target() => Object.FindObjectsOfType<HealthManager>()
        .FirstOrDefault(health => health.gameObject.name == _boss || health.gameObject.name == _boss + "(Clone)");

    private static bool IsCopyOf(string name, string boss)
    {
        string bare = name.EndsWith("(Clone)") ? name.Substring(0, name.Length - "(Clone)".Length) : name;
        return bare == boss || (bare.StartsWith(boss + " ") && int.TryParse(bare.Substring(boss.Length + 1), out _));
    }

    private HealthManager NearestLive()
    {
        Vector3 hero = HeroController.instance.transform.position;
        return Object.FindObjectsOfType<HealthManager>()
            .Where(health => !health.isDead && IsCopyOf(health.gameObject.name, _boss))
            .OrderBy(health => (health.transform.position - hero).sqrMagnitude)
            .FirstOrDefault();
    }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero.cState.dead) return StepResult.Failed($"the knight died after {_attacks} swings");
        HealthManager boss;
        if (_every)
        {
            boss = NearestLive();
            // The young appear only once their mother's corpse bursts, so none alive before the first swing is waited for.
            if (boss == null) return _attacks > 0 ? StepResult.Succeeded($"defeated every {_boss} after {_attacks} swings")
                : StepResult.Waiting($"waiting for a live {_boss}");
            if (boss != _lastTarget)
            {
                _lastTarget = boss;
                _lastHp = -1;
                _misses = 0;
            }
        }
        else
        {
            boss = Target();
            // Some bosses are removed in the frame they die, so a damaged boss that vanishes counts as a kill.
            // Right after a change of scene host the active copy may not exist yet, so a boss never hit is waited for.
            if (boss == null) return _attacks > 0 && _lastHp >= 0 ? StepResult.Succeeded($"defeated after {_attacks} swings")
                : StepResult.Waiting($"waiting for an active {_boss}");
            if (boss.isDead) return _attacks > 0 ? StepResult.Succeeded($"defeated after {_attacks} swings")
                : StepResult.Failed($"{_boss} died without a swing");
        }

        if (_lastHp >= 0 && boss.hp < _lastHp) _misses = 0;
        _lastHp = boss.hp;
        if (hero.cState.onGround) _floor = hero.transform.position.y;
        // A boss can swap between several colliders, so any live one makes it reachable.
        Collider2D body = boss.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled && !collider.isTrigger)
            ?? boss.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled);
        if (body == null || boss.IsInvincible)
        {
            // A burrowed boss only comes out for a knight standing in range, so it falls to the floor here.
            hero.AffectedByGravity(true);
            Vector3 ground = hero.transform.position;
            // Moved only when out of range: following it every frame drags the knight through walls and gates.
            if (Mathf.Abs(ground.x - boss.transform.position.x) > Lure * 2f)
            {
                ground.x = boss.transform.position.x - Lure;
                hero.transform.position = ground;
            }
            return StepResult.Waiting($"{_boss} not attackable; {_attacks} swings");
        }

        hero.AffectedByGravity(false);
        float side = hero.transform.position.x <= body.bounds.center.x ? -1f : 1f;
        // A boss sinking into the ground keeps its collider on for a while; following its centre down would put the
        // knight inside the floor, where it falls out of the room, so the knight never goes below the floor it stood on.
        float height = float.IsNaN(_floor) ? body.bounds.center.y : Mathf.Max(body.bounds.center.y, _floor);
        var spot = new Vector3(body.bounds.center.x + side * (body.bounds.extents.x + Gap), height, hero.transform.position.z);
        hero.transform.position = spot;
        hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        if (side < 0f) hero.FaceRight(); else hero.FaceLeft();
        if (Time.unscaledTime - _lastAttack > Interval && !hero.cState.attacking)
        {
            _lastAttack = Time.unscaledTime;
            _attacks++;
            if (++_misses > MissLimit) return StepResult.Failed($"{_misses} aimed swings without damage; hp {boss.hp}, target {boss.name} at {boss.transform.position}");
            hero.Attack(GlobalEnums.AttackDirection.normal);
        }

        return StepResult.Waiting($"{_attacks} swings; boss hp {boss.hp}");
    }
}
