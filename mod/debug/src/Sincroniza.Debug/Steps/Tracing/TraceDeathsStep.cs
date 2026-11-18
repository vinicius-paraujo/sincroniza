using System;
using System.Globalization;
using System.IO;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes every enemy death of this copy with its health and the calls that led to it, so a death that nobody
    /// dealt, such as one raised while the room is being left, can be traced to whatever raised it.
    /// </summary>
    public sealed class TraceDeathsStep : IStep
    {
        private static string _file;
        private readonly string _folder;

        public TraceDeathsStep(string folder) { _folder = folder; }
        public string Description => "trace enemy deaths";

        public void Start()
        {
            Directory.CreateDirectory(_folder);
            if (_file == null) { On.HealthManager.Die += Trace; On.HealthManager.TakeDamage += Damage; }
            _file = Path.Combine(_folder, "deaths.txt");
        }

        public StepResult Poll() => StepResult.Succeeded("tracing deaths to " + _file);

        private static void Damage(On.HealthManager.orig_TakeDamage orig, HealthManager self, HitInstance hit)
        {
            var before = self.hp;
            orig(self, hit);
            Write(string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} DAMAGE {1} ({2}) {3}->{4} from {5} {6} x{7} host {8}{9}",
                DateTime.Now, self.name, self.gameObject.activeInHierarchy ? "on" : "off", before, self.hp,
                hit.Source == null ? "none" : hit.Source.name, hit.DamageDealt, hit.Multiplier, StartReport.SceneHost, Environment.NewLine));
        }

        private static void Write(string text)
        {
            try { File.AppendAllText(_file, text); } catch (Exception) { }
        }

        private static void Trace(On.HealthManager.orig_Die orig, HealthManager self, float? direction, AttackTypes type, bool ignoreEvasion)
        {
            try
            {
                File.AppendAllText(_file, string.Format(CultureInfo.InvariantCulture,
                    "{0:HH:mm:ss.fff} DIE {1} hp {2} scene {3} type {4} host {5}{6}{7}{6}{6}",
                    DateTime.Now, self.name, self.hp, Game.Scene, type, StartReport.SceneHost, Environment.NewLine, Environment.StackTrace));
            }
            catch (Exception)
            {
                // Tracing must never stop the death itself.
            }
            orig(self, direction, type, ignoreEvasion);
        }
    }
}
