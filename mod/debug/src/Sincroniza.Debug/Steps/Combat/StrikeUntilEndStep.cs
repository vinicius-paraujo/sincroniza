using System.Linq;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Lands hits on the listed bodies until the fight ends. A boss with several bodies changes phase through its
    /// hits, not its health, so one lethal blow would leave its armour standing.
    /// </summary>
    public sealed class StrikeUntilEndStep : IStep
    {
        private const float Interval = 0.4f;
        private const int Damage = 40;
        private readonly string[] _bodies;
        private float _last;
        private int _hits;

        public StrikeUntilEndStep(string bodies) { _bodies = bodies.Split(',').Select(name => name.Trim()).ToArray(); }

        public string Description => $"strike {string.Join(", ", _bodies)} until the fight ends";

        public void Start() { }

        public StepResult Poll()
        {
            if (Object.FindObjectOfType<SpectatorClient>()?.Fight?.Active != true) return StepResult.Succeeded($"fight ended after {_hits} hits");
            if (Time.unscaledTime - _last < Interval) return StepResult.Waiting($"{_hits} hits; " + string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(b => _bodies.Contains(b.gameObject.name.Replace("(Clone)", ""))).Select(b => $"{b.gameObject.name} hp {b.hp} dead {b.isDead} invincible {b.IsInvincible}")));
            _last = Time.unscaledTime;
            var hero = HeroController.instance.gameObject;
            foreach (var body in Object.FindObjectsOfType<HealthManager>())
            {
                var name = body.gameObject.name.Replace("(Clone)", "");
                if (body.isDead || !_bodies.Contains(name)) continue;
                body.Hit(new HitInstance
                {
                    Source = hero,
                    AttackType = AttackTypes.Nail,
                    DamageDealt = Damage,
                    Multiplier = 1f,
                    MagnitudeMultiplier = 1f,
                    Direction = 0f,
                    IgnoreInvulnerable = true,
                });
                _hits++;
            }

            return StepResult.Waiting($"{_hits} hits; " + string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(b => _bodies.Contains(b.gameObject.name.Replace("(Clone)", ""))).Select(b => $"{b.gameObject.name} hp {b.hp} dead {b.isDead} invincible {b.IsInvincible}")));
        }
    }
}
