using GlobalEnums;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Skips every skippable cutscene in a game opened to run scenarios, as a player pressing any key would, so a
/// scenario that lands on the opening cinematic goes on without waiting for it.
/// </summary>
/// <remarks>
/// The game skips a cutscene when a key is pressed while its skip mode allows it. A skip prompt needs two presses;
/// both lead to the same skip, which is asked once per cutscene state, with a pause to let it take effect.
/// </remarks>
public sealed class CutsceneSkipper : MonoBehaviour
{
    private const float Pause = 1f;
    private float _nextTry;

    public static void Attach(GameObject host) => host.AddComponent<CutsceneSkipper>();

    private void Update()
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.inputHandler == null || Time.unscaledTime < _nextTry) return;
        if (gm.gameState != GameState.CUTSCENE) return;
        SkipPromptMode mode = gm.inputHandler.skipMode;
        if (mode != SkipPromptMode.SKIP_INSTANT && mode != SkipPromptMode.SKIP_PROMPT) return;
        _nextTry = Time.unscaledTime + Pause;
        gm.SkipCutscene();
    }
}
