using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses {
    /// <summary>
    /// Divides the damage of every hit on a known boss by N. Only the damage changes; the boss's health and
    /// the thresholds where it changes phase stay as the game sets them, so the phases keep their proportions.
    /// </summary>
    public sealed class BossDamage {
        private readonly BossCatalog _bosses;
        private readonly Func<int> _players;
        private readonly ILog _log;
        private readonly Dictionary<HealthManager, DamageShare> _shares = new Dictionary<HealthManager, DamageShare>();

        public BossDamage(BossCatalog bosses, Func<int> players, ILog log) {
            _bosses = bosses;
            _players = players;
            _log = log;
        }

        public void Register() {
            On.HealthManager.TakeDamage += OnTakeDamage;
            // A new scene brings new boss instances, and the carried fractions belong to the old ones.
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, __) => _shares.Clear();
        }

        private void OnTakeDamage(On.HealthManager.orig_TakeDamage orig, HealthManager self, HitInstance hit) {
            if (IsBoss(self)) {
                // The game rounds damage times multiplier; dividing that total keeps nail arts and charms intact.
                var full = Mathf.RoundToInt(hit.DamageDealt * hit.Multiplier);
                var players = _players();
                hit.DamageDealt = ShareOf(self).Apply(full, players);
                hit.Multiplier = 1f;
                _log.Debug($"{self.name}: {hit.AttackType} from {(hit.Source != null ? hit.Source.name : "nothing")}, " +
                           $"{full} damage divided by {players} = {hit.DamageDealt}, health {self.hp}.");
            }

            orig(self, hit);
        }

        private bool IsBoss(HealthManager health) {
            var scene = health.gameObject.scene.name;
            return _bosses.InScene(scene).Any(fight => fight.Bosses.Contains(health.gameObject.name, StringComparer.Ordinal));
        }

        private DamageShare ShareOf(HealthManager health) {
            if (!_shares.TryGetValue(health, out var share)) {
                share = new DamageShare();
                _shares[health] = share;
            }

            return share;
        }
    }
}
