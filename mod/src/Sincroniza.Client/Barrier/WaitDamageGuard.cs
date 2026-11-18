using System;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// Keeps damage out of a fight that has not started: a held boss cannot be hurt, and a knight walked out after
    /// giving up is not hurt by enemies.
    /// </summary>
    internal sealed class WaitDamageGuard
    {
        private readonly FightStarts _starts;
        private readonly HitStartGate _hitStarts;
        private readonly Func<string, bool> _preparing;
        private readonly Func<bool> _retreating;

        public WaitDamageGuard(FightStarts starts, HitStartGate hitStarts, Func<string, bool> preparing, Func<bool> retreating)
        {
            _starts = starts;
            _hitStarts = hitStarts;
            _preparing = preparing;
            _retreating = retreating;
        }

        public void Register()
        {
            On.HeroController.TakeDamage += (original, hero, source, side, damage, hazard) =>
            {
                // A knight walked out after giving up is not hurt by enemies, but hazards still send it to safe ground.
                if (_retreating() && hazard <= 1) return;
                var health = source != null ? source.GetComponentInParent<HealthManager>() : null;
                // Replicas do not run the host's waiting FSM; use encounter readiness for both directions of damage.
                if (health == null || !Blocks(health)) original(hero, source, side, damage, hazard);
            };
            // DamageEnemies emits the native waking event before applying damage. A retained hit must not kill the boss.
            On.HealthManager.TakeDamage += (original, health, hit) =>
            {
                if (!Blocks(health)) original(health, hit);
            };
            On.HealthManager.ApplyExtraDamage += (original, health, damage) =>
            {
                if (!Blocks(health)) original(health, damage);
            };
        }

        private bool Blocks(HealthManager health)
        {
            var fight = _hitStarts.FightFor(health.gameObject);
            return _starts.IsHeldBoss(health) || (fight != null && _preparing(fight.Id));
        }
    }
}
