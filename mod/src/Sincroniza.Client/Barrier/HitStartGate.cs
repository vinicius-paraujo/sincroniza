using System;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Bosses;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>Records local attacks before native wake events or HKMP damage forwarding.</summary>
    public sealed class HitStartGate
    {
        private readonly FightStarts _starts;
        private readonly Func<string, bool> _isPreparing;
        private readonly Action<string> _confirm;
        private readonly Func<bool> _spectating;
        private Hook _damageHook;
        private Hook _slashHook;

        public HitStartGate(FightStarts starts, Func<string, bool> isPreparing, Action<string> confirm, Func<bool> spectating = null)
        {
            _starts = starts;
            _isPreparing = isPreparing;
            _confirm = confirm;
            _spectating = spectating;
        }

        public void Register()
        {
            // The nail's PlayMaker damage path does not use DamageEnemies.DoDamage.
            _slashHook = new Hook(typeof(NailSlash).GetMethod("OnTriggerEnter2D", BindingFlags.Instance | BindingFlags.NonPublic),
                (Action<Action<NailSlash, Collider2D>, NailSlash, Collider2D>)OnSlash);
            _damageHook = new Hook(typeof(DamageEnemies).GetMethod("DoDamage", BindingFlags.Instance | BindingFlags.NonPublic),
                (Action<Action<DamageEnemies, GameObject>, DamageEnemies, GameObject>)OnDamage);
        }

        private void OnSlash(Action<NailSlash, Collider2D> original, NailSlash source, Collider2D target)
        {
            // Replicated slashes must never confirm readiness on behalf of this client.
            var local = HeroController.instance != null
                && source.gameObject.GetComponentInParent<HeroController>() == HeroController.instance;
            if (local && _spectating?.Invoke() == true) return;
            if (!local || !TryHit(target?.gameObject)) original(source, target);
        }

        private void OnDamage(Action<DamageEnemies, GameObject> original, DamageEnemies source, GameObject target)
        {
            // Stop local attack dispatch before HKMP can forward spectator hits to the scene host.
            if (_spectating?.Invoke() != true && !TryHit(target)) original(source, target);
        }

        public BossFight FightFor(GameObject target)
        {
            var health = target?.GetComponentInParent<HealthManager>();
            if (health == null) return null;
            return _starts.InScene(health.gameObject.scene.name).FirstOrDefault(fight =>
                fight.Bosses.Any(name => health.gameObject.name == name || health.gameObject.name == name + "(Clone)"));
        }

        /// <summary>Consumes hits before combat, including on an HKMP replica with disabled AI.</summary>
        public bool TryHit(GameObject target)
        {
            var fight = FightFor(target);
            if (fight == null || !_isPreparing(fight.Id)) return false;
            // Sensor and dialogue bosses also reject damage, but a hit must not confirm their activation.
            if (fight.RequiresHit) _confirm(fight.Id);
            // Do not forward this hit: it could wake the scene host or consume health before everyone confirms.
            _starts.ActivateHitStart(fight.Id);
            return true;
        }
    }
}
