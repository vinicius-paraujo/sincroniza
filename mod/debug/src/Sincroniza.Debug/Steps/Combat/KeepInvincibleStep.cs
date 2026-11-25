using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Keeps the knight invincible in the background until the scenario ends or a later step stops it. A single
/// write is not enough during a fight: releasing a fight wait restores whatever invincibility the knight had when
/// the wait began. Long batteries need both knights alive for the whole fight, however long the boss lasts.
/// </summary>
public sealed class KeepInvincibleStep : IStep
{
    private readonly bool _keep;

    public KeepInvincibleStep(bool keep) { _keep = keep; }

    public string Description => _keep ? "keep the knight invincible in the background" : "stop keeping the knight invincible";

    /// <summary>Whether the knight died while kept invincible, which only a fall outside the rules can cause.</summary>
    public static bool Died { get; private set; }

    public static void StopAll()
    {
        foreach (Keeper old in Object.FindObjectsOfType<Keeper>()) Object.Destroy(old.gameObject);
    }

    public void Start()
    {
        StopAll();
        if (!_keep) return;
        Died = false;
        Keeper keeper = new GameObject("Sincroniza invincibility keeper").AddComponent<Keeper>();
        Object.DontDestroyOnLoad(keeper.gameObject);
    }

    public StepResult Poll() => StepResult.Succeeded();

    private sealed class Keeper : MonoBehaviour
    {
        private void Update()
        {
            if (HeroController.instance != null && HeroController.instance.cState.dead) Died = true;
            if (PlayerData.instance != null && !PlayerData.instance.GetBool("isInvincible")) PlayerData.instance.SetBool("isInvincible", true);
        }
    }
}

public sealed class ExpectNoDeathStep : IStep
{
    public string Description => "expect the knight not to have died";
    public void Start() { }
    public StepResult Poll() => KeepInvincibleStep.Died ? StepResult.Failed("the knight died") : StepResult.Succeeded("no death");
}
