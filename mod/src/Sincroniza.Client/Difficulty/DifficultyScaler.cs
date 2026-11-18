using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Difficulty;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Difficulty
{
    /// <summary>
    /// Applies each entity's difficulty profile in the game. Damage taken is divided by the profile's factor;
    /// only the damage changes, so health and the thresholds where bosses change phase stay as the game sets them.
    /// </summary>
    public sealed class DifficultyScaler
    {
        private const string EliteResource = "Sincroniza.Difficulty.elite-enemies.json";

        private readonly DifficultyCatalog _catalog;
        private readonly Func<string, int> _players;
        private readonly ILog _log;
        private readonly Dictionary<HealthManager, DamageShare> _shares = new Dictionary<HealthManager, DamageShare>();

        public DifficultyScaler(BossCatalog fights, Func<string, int> players, ILog log)
        {
            _catalog = new DifficultyCatalog(fights, LoadElite());
            _players = players;
            _log = log;
        }

        public void Register()
        {
            On.HealthManager.TakeDamage += OnTakeDamage;
            // Charm clouds and similar effects lower health through their own path, which skips TakeDamage and the
            // enemy's invincibility; without this they would hit every adjusted enemy at full strength.
            On.HealthManager.ApplyExtraDamage += OnApplyExtraDamage;
            // A new scene brings new enemy instances, and the carried fractions belong to the old ones.
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, __) => _shares.Clear();
        }

        private void OnTakeDamage(On.HealthManager.orig_TakeDamage orig, HealthManager self, HitInstance hit)
        {
            // The game rounds damage times multiplier; dividing that total keeps nail arts and charms intact.
            var full = Mathf.RoundToInt(hit.DamageDealt * hit.Multiplier);
            if (Scaled(self, full, $"{hit.AttackType} from {(hit.Source != null ? hit.Source.name : "nothing")}", out var share))
            {
                hit.DamageDealt = share;
                hit.Multiplier = 1f;
            }

            orig(self, hit);
        }

        private void OnApplyExtraDamage(On.HealthManager.orig_ApplyExtraDamage orig, HealthManager self, int damage)
        {
            orig(self, Scaled(self, damage, "extra damage", out var share) ? share : damage);
        }

        /// <summary>The damage left after the entity's profile divides it; false when the entity has no profile.</summary>
        private bool Scaled(HealthManager self, int full, string origin, out int share)
        {
            share = full;
            var profile = _catalog.For(self.gameObject.scene.name, self.gameObject.name);
            var curve = profile?.Curve(Adjustment.DamageTaken);
            if (curve == null) return false;
            var factor = curve.Factor(_players(self.gameObject.scene.name));
            share = ShareOf(self).Apply(full, factor);
            _log.Debug($"{self.name} ({profile.Name}): {origin}, {full} damage divided by {factor} = {share}, health {self.hp}.");
            return true;
        }

        private DamageShare ShareOf(HealthManager health)
        {
            if (!_shares.TryGetValue(health, out var share))
            {
                share = new DamageShare();
                _shares[health] = share;
            }

            return share;
        }

        private static IEnumerable<string> LoadElite()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(EliteResource))
            using (var reader = new StreamReader(stream))
            {
                return JObject.Parse(reader.ReadToEnd())["enemies"].ToObject<List<string>>();
            }
        }
    }
}
