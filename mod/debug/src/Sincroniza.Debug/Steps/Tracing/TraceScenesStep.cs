using System;
using System.Globalization;
using System.IO;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes every room change of this copy, with the calls that asked for it, and every room the game loads or
    /// makes active, so a room that reloads under a player, wiping what HKMP had registered there, can be traced to
    /// whatever reloaded it. Each copy writes to its own folder, unlike the shared mod log.
    /// </summary>
    public sealed class TraceScenesStep : IStep
    {
        private static string _file;
        private readonly string _folder;

        public TraceScenesStep(string folder) { _folder = folder; }
        public string Description => "trace room changes";

        public void Start()
        {
            Directory.CreateDirectory(_folder);
            if (_file == null)
            {
                On.GameManager.BeginSceneTransition += Transition;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) =>
                    Write($"ACTIVE {from.name} -> {to.name} host {StartReport.SceneHost}");
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
                {
                    Write($"LOADED {scene.name} ({mode}) host {StartReport.SceneHost} {Hero()}");
                    Watch();
                };
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded += scene => Write($"UNLOADED {scene.name} {Hero()}");
            }
            _file = Path.Combine(_folder, "scenes.txt");
            Watch();
        }

        // Where the knight hangs in the hierarchy: one parented to an object of the room it leaves goes with that room.
        private static string Hero()
        {
            var hero = HeroController.instance;
            if (hero == null) return "hero none";
            var chain = new System.Text.StringBuilder("hero ");
            for (var t = hero.transform; t != null; t = t.parent) chain.Append(t == hero.transform ? t.name : " < " + t.name);
            return chain + $" in scene {hero.gameObject.scene.name}";
        }

        private static void Watch()
        {
            var hero = HeroController.instance;
            if (hero != null && hero.GetComponent<HeroWatch>() == null) hero.gameObject.AddComponent<HeroWatch>();
        }

        // Unity gives no caller for a destruction; the moment, against the rooms' loads and unloads, tells what took it.
        private sealed class HeroWatch : UnityEngine.MonoBehaviour
        {
            private void OnDestroy() => Write($"HERO DESTROYED in {Game.Scene}, parent {(transform.parent == null ? "none" : transform.parent.name)}, scene {gameObject.scene.name}");
        }

        public StepResult Poll() => StepResult.Succeeded("tracing room changes to " + _file);

        private static void Transition(On.GameManager.orig_BeginSceneTransition orig, GameManager self, GameManager.SceneLoadInfo info)
        {
            Write($"TRANSITION to {info.SceneName} through {info.EntryGateName} from {Game.Scene} host {StartReport.SceneHost} {Hero()}{Environment.NewLine}{Environment.StackTrace}");
            orig(self, info);
        }

        private static void Write(string text)
        {
            if (_file == null) return;
            try
            {
                File.AppendAllText(_file, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} {1}{2}", DateTime.Now, text, Environment.NewLine));
            }
            catch (Exception)
            {
                // Tracing must never stop the room change itself.
            }
        }
    }
}
