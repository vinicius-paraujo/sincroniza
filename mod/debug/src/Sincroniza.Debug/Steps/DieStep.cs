using System.Collections.Generic;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps {
    public sealed class DieStep : IStep {
        private static readonly List<string> Scenes = new List<string>();
        private static bool _tracking;
        public static bool VisitedBench => Scenes.Contains(PlayerData.instance.respawnScene);
        public string Description => "start a complete native death";
        public void Start() {
            Scenes.Clear();
            if (!_tracking) {
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, scene) => Scenes.Add(scene.name);
                _tracking = true;
            }
            // The placement helper disables damage. Starting Die exercises the real death and shade without a hitbox dependency.
            PlayerData.instance.SetBool("isInvincible", false);
            PlayerData.instance.SetInt("health", 0);
            HeroController.instance.StartCoroutine("Die");
        }

        public StepResult Poll() => HeroController.instance.cState.dead
            ? StepResult.Succeeded("native death started") : StepResult.Waiting("waiting for Die");
    }
}
