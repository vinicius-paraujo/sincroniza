using UnityEngine;

namespace Sincroniza.Client.Connection {
    /// <summary>
    /// Enters the current room again through its nearest entrance. HKMP only tells the server which room a player
    /// is in when the player enters it, and decides then who simulates the room; a connection made from inside the
    /// game skips both, so the room is entered again to go through them like any player walking in.
    /// </summary>
    public static class RoomReload {
        /// <returns>The entrance used, or null when the room has none.</returns>
        public static string Reload() {
            var hero = HeroController.instance;
            var game = GameManager.instance;
            if (hero == null || game == null) return null;

            var gate = Nearest(hero.transform.position);
            if (gate == null) return null;

            game.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = game.sceneName,
                EntryGateName = gate.name,
                EntryDelay = 0f,
                Visualization = GameManager.SceneLoadVisualizations.Default,
                AlwaysUnloadUnusedAssets = false,
            });
            return $"{game.sceneName} through {gate.name}";
        }

        // A door needs the player to press up to leave, so plain passages are preferred when the room has one.
        private static TransitionPoint Nearest(Vector3 position) {
            TransitionPoint best = null;
            var bestScore = float.MaxValue;
            foreach (var gate in Object.FindObjectsOfType<TransitionPoint>()) {
                if (string.IsNullOrEmpty(gate.targetScene)) continue;
                var score = (gate.transform.position - position).sqrMagnitude * (gate.isADoor ? 4f : 1f);
                if (score < bestScore) {
                    bestScore = score;
                    best = gate;
                }
            }

            return best;
        }
    }
}
