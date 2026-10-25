using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Difficulty;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Difficulty {
    /// <summary>
    /// Applies each entity's difficulty profile in the game. Damage taken is divided by the profile's factor;
    /// only the damage changes, so health and the thresholds where bosses change phase stay as the game sets them.
    /// </summary>
    public sealed class DifficultyScaler {
        private const string EliteResource = "Sincroniza.Difficulty.elite-enemies.json";

        private readonly DifficultyCatalog _catalog;
        private readonly Func<string, int> _players;
        private readonly ILog _log;
        private readonly Dictionary<HealthManager, DamageShare> _shares = new Dictionary<HealthManager, DamageShare>();

        public DifficultyScaler(BossCatalog fights, Func<string, int> players, ILog log) {
            _catalog = new DifficultyCatalog(fights, LoadElite());
            _players = players;
            _log = log;
        }

        public void Register() {
            On.HealthManager.TakeDamage += OnTakeDamage;
            // A new scene brings new enemy instances, and the carried fractions belong to the old ones.
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, __) => _shares.Clear();
        }

        private void OnTakeDamage(On.HealthManager.orig_TakeDamage orig, HealthManager self, HitInstance hit) {
            var profile = _catalog.For(self.gameObject.scene.name, self.gameObject.name);
            var curve = profile?.Curve(Adjustment.DamageTaken);
            if (curve != null) {
                // The game rounds damage times multiplier; dividing that total keeps nail arts and charms intact.
                var full = Mathf.RoundToInt(hit.DamageDealt * hit.Multiplier);
                var factor = curve.Factor(_players(self.gameObject.scene.name));
                hit.DamageDealt = ShareOf(self).Apply(full, factor);
                hit.Multiplier = 1f;
                _log.Debug($"{self.name} ({profile.Name}): {hit.AttackType} from {(hit.Source != null ? hit.Source.name : "nothing")}, " +
                           $"{full} damage divided by {factor} = {hit.DamageDealt}, health {self.hp}.");
            }

            orig(self, hit);
        }

        private DamageShare ShareOf(HealthManager health) {
            if (!_shares.TryGetValue(health, out var share)) {
                share = new DamageShare();
                _shares[health] = share;
            }

            return share;
        }

        private static IEnumerable<string> LoadElite() {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(EliteResource))
            using (var reader = new StreamReader(stream)) {
                return JObject.Parse(reader.ReadToEnd())["enemies"].ToObject<List<string>>();
            }
        }
    }
}
