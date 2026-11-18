using System.Globalization;
using GlobalEnums;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class FatalSpikeStep : IStep, IForcedStep
    {
        private readonly string _target;
        private string _failure;

        public FatalSpikeStep(string target) => _target = target;
        public string Description => $"take lethal spike damage from {_target}";

        public void Start()
        {
            var target = GameObject.Find(_target);
            var damage = target?.GetComponent<DamageHero>();
            var collider = target?.GetComponent<Collider2D>();
            if (damage == null || damage.hazardType != 2 || damage.damageDealt <= 0
                || collider == null || !collider.enabled)
            {
                _failure = $"{_target} is not an active spike collider in {Game.Scene}";
                return;
            }
            var hero = HeroController.instance;
            var data = PlayerData.instance;
            data.health = 1;
            data.healthBlue = 0;
            data.SetBool("isInvincible", false);
            hero.RegainControl();
            hero.StartAnimationControl();
            hero.cState.invulnerable = false;
            // Physics must deliver the hit so the scenario also covers the native hazard collision path.
            var destination = collider.bounds.center;
            destination.z = hero.transform.position.z;
            hero.transform.position = destination;
        }

        public StepResult Poll() => _failure != null ? StepResult.Failed(_failure)
            : HeroController.instance.cState.dead ? StepResult.Succeeded($"native spike death in {Game.Scene}")
            : StepResult.Waiting($"health {PlayerData.instance.health}; waiting for spike collision");
    }

    public sealed class FatalHitStep : IStep, IForcedStep
    {
        public string Description => "take a fatal hit through the native damage path";

        public void Start()
        {
            var hero = HeroController.instance;
            hero.RegainControl();
            hero.StartAnimationControl();
            hero.cState.invulnerable = false;
            PlayerData.instance.SetBool("isInvincible", false);
            hero.TakeDamage(null, CollisionSide.other, 1000, 1);
        }

        public StepResult Poll() => HeroController.instance.cState.dead
            ? StepResult.Succeeded("fatal damage started native death")
            : StepResult.Waiting($"health {PlayerData.instance.health}; waiting for native death");
    }

    public sealed class ExpectGeoDisplayStep : IStep
    {
        private readonly int _expected;
        private float _since;

        public ExpectGeoDisplayStep(int expected) => _expected = expected;
        public string Description => $"expect displayed Geo = {_expected} for one second";
        public void Start() => _since = Time.unscaledTime;

        public StepResult Poll()
        {
            var text = HeroController.instance?.geoCounter?.geoTextMesh?.text;
            var matches = text == _expected.ToString(CultureInfo.InvariantCulture);
            if (!matches) _since = Time.unscaledTime;
            var detail = $"displayed Geo {text ?? "unavailable"}, saved Geo {PlayerData.instance.geo}, shade {PlayerData.instance.geoPool}";
            return matches && Time.unscaledTime - _since >= 1f
                ? StepResult.Succeeded(detail) : StepResult.Waiting(detail);
        }
    }
}
