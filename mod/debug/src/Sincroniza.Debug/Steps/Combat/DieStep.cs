using System.Collections.Generic;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

public sealed class DieStep : IStep, IForcedStep
{
    private static readonly List<string> Scenes = new List<string>();
    private static bool s_tracking;
    private static bool s_hooked;
    private static bool s_reached;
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

    internal static bool Reached => s_reached;

    private void Prepare()
    {
        Scenes.Clear();
        s_reached = false;
        if (!s_hooked) { Modding.ModHooks.BeforePlayerDeadHook += () => s_reached = true; s_hooked = true; }
        if (!s_tracking)
        {
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, scene) => Scenes.Add(scene.name);
            s_tracking = true;
        }
    }

    // cState.dead is set one frame before GameManager.PlayerDead; only the hook proves the death went on.
    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        return s_reached ? StepResult.Succeeded("native death reached GameManager.PlayerDead")
            : StepResult.Waiting($"waiting for the death hook: dead {hero.cState.dead}, layer {hero.gameObject.layer}, input {hero.acceptingInput}");
    }
}
