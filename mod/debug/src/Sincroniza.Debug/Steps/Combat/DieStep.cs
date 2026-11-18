using System.Collections.Generic;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    public sealed class DieStep : IStep, IForcedStep
    {
        private static readonly List<string> Scenes = new List<string>();
        private static bool _tracking;
        private static bool _hooked;
        private static bool _reached;
        public static bool VisitedBench => Scenes.Contains(PlayerData.instance.respawnScene);
        internal static void Track() => new DieStep().Prepare();
        public string Description => "start a complete native death";
        public void Start()
        {
            Prepare();
            // The placement helper disables damage. Starting Die exercises the real death and shade without a hitbox dependency.
            PlayerData.instance.SetBool("isInvincible", false);
            PlayerData.instance.SetInt("health", 0);
            HeroController.instance.StartCoroutine("Die");
        }

        internal static bool Reached => _reached;

        private void Prepare()
        {
            Scenes.Clear();
            _reached = false;
            if (!_hooked) { Modding.ModHooks.BeforePlayerDeadHook += () => _reached = true; _hooked = true; }
            if (!_tracking)
            {
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, scene) => Scenes.Add(scene.name);
                _tracking = true;
            }
        }

        // cState.dead is set one frame before GameManager.PlayerDead; only the hook proves the death went on.
        public StepResult Poll()
        {
            var hero = HeroController.instance;
            return _reached ? StepResult.Succeeded("native death reached GameManager.PlayerDead")
                : StepResult.Waiting($"waiting for the death hook: dead {hero.cState.dead}, layer {hero.gameObject.layer}, input {hero.acceptingInput}");
        }
    }
}
