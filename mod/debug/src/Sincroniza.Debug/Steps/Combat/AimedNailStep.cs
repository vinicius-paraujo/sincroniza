using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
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
        private float _lastAttack;
        private int _attacks;
        private int _misses;
        private int _lastHp = -1;

        public AimedNailStep(string boss) { _boss = boss; }

        public string Description => $"kill {_boss} with aimed native nail swings";

        // The slash hitbox comes from the hero's animation, which needs control back after the scripted approach.
        public void Start()
        {
            var hero = HeroController.instance;
            hero.RegainControl();
            hero.StartAnimationControl();
            hero.AffectedByGravity(false);
        }

        // A change of scene host leaves an inactive copy behind that can never be hit, so only active copies count.
        private HealthManager Target() => Object.FindObjectsOfType<HealthManager>()
            .FirstOrDefault(health => health.gameObject.name == _boss || health.gameObject.name == _boss + "(Clone)");

        public StepResult Poll()
        {
            var boss = Target();
            var hero = HeroController.instance;
            if (hero.cState.dead) return StepResult.Failed($"the knight died after {_attacks} swings");
            // Some bosses are removed in the frame they die, so a damaged boss that vanishes counts as a kill.
            // Right after a change of scene host the active copy may not exist yet, so a boss never hit is waited for.
            if (boss == null) return _attacks > 0 && _lastHp >= 0 ? StepResult.Succeeded($"defeated after {_attacks} swings")
                : StepResult.Waiting($"waiting for an active {_boss}");
            if (boss.isDead) return _attacks > 0 ? StepResult.Succeeded($"defeated after {_attacks} swings")
                : StepResult.Failed($"{_boss} died without a swing");
            if (_lastHp >= 0 && boss.hp < _lastHp) _misses = 0;
            _lastHp = boss.hp;
            // A boss can swap between several colliders, so any live one makes it reachable.
            var body = boss.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled && !collider.isTrigger)
                ?? boss.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled);
            if (body == null || boss.IsInvincible)
            {
                // A burrowed boss only comes out for a knight standing in range, so it falls to the floor here.
                hero.AffectedByGravity(true);
                var ground = hero.transform.position;
                // Moved only when out of range: following it every frame drags the knight through walls and gates.
                if (Mathf.Abs(ground.x - boss.transform.position.x) > Lure * 2f)
                {
                    ground.x = boss.transform.position.x - Lure;
                    hero.transform.position = ground;
                }
                return StepResult.Waiting($"{_boss} not attackable; {_attacks} swings");
            }

            hero.AffectedByGravity(false);
            var side = hero.transform.position.x <= body.bounds.center.x ? -1f : 1f;
            var spot = new Vector3(body.bounds.center.x + side * (body.bounds.extents.x + Gap), body.bounds.center.y, hero.transform.position.z);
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
}
