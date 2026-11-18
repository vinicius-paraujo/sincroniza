using UnityEngine;

namespace Sincroniza.Client.Connection;

/// <summary>
/// Re-enters the room so HKMP registers it again after connecting from inside the game. A seated knight uses
/// the native bench spawn; other players use the nearest entrance.
/// </summary>
public static class RoomReload
{
    /// <returns>The entrance used, or null when the room has none.</returns>
    public static string Reload()
    {
        HeroController hero = HeroController.instance;
        GameManager game = GameManager.instance;
        if (hero == null || game == null) return null;

        PlayerData data = PlayerData.instance;
        if (data.atBench && data.respawnScene == game.sceneName)
        {
            // An entrance would leave the seated knight away from the bench and skip its seat assignment.
            game.ReadyForRespawn(false);
            return $"{game.sceneName} at {data.respawnMarkerName}";
        }

        TransitionPoint gate = Nearest(hero.transform.position);
        if (gate == null) return null;

        game.BeginSceneTransition(new GameManager.SceneLoadInfo
        {
            SceneName = game.sceneName,
            EntryGateName = gate.name,
            EntryDelay = 0f,
            Visualization = GameManager.SceneLoadVisualizations.Default,
            AlwaysUnloadUnusedAssets = false,
        });
        return $"{game.sceneName} through {gate.name}";
    }

    // A door needs the player to press up to leave, so plain passages are preferred when the room has one.
    private static TransitionPoint Nearest(Vector3 position)
    {
        TransitionPoint best = null;
        float bestScore = float.MaxValue;
        foreach (TransitionPoint gate in Object.FindObjectsOfType<TransitionPoint>())
        {
            if (string.IsNullOrEmpty(gate.targetScene)) continue;
            float score = (gate.transform.position - position).sqrMagnitude * (gate.isADoor ? 4f : 1f);
            if (score < bestScore)
            {
                bestScore = score;
                best = gate;
            }
        }

        return best;
    }
}
