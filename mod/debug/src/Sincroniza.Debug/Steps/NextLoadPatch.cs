using System.Collections.Generic;
using System.Linq;
using Modding;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Prepares the next save a person loads through the game's own menus, such as HKMP's multiplayer menu:
    /// saving is switched off, save fields and room memories are changed in memory, and the knight is
    /// taken to a room once it is in control.
    /// </summary>
    public sealed class NextLoadPatch : MonoBehaviour {
        private Dictionary<string, bool> _fields;
        private string _scene;
        private string[] _forget;
        private string _gate;
        private bool _travelPending;
        private int _slot;

        public static void Arm(int slot, Dictionary<string, bool> fields, string scene, string[] forget, string gate) {
            var host = new GameObject("Sincroniza Debug Next Load");
            DontDestroyOnLoad(host);
            var patch = host.AddComponent<NextLoadPatch>();
            patch._slot = slot;
            patch._fields = fields;
            patch._scene = scene;
            patch._forget = forget;
            patch._gate = gate;
            ModHooks.SavegameLoadHook += patch.OnLoaded;
        }

        private void OnLoaded(int slot) {
            // Only the test save is prepared; any other save is played as it is, with saving on.
            if (slot != _slot) {
                Modding.Logger.Log($"[Sincroniza Debug] Slot {slot} loaded; only slot {_slot} is prepared.");
                return;
            }

            ModHooks.SavegameLoadHook -= OnLoaded;
            GameManager.instance.gameConfig.disableSaveGame = true;

            foreach (var field in _fields) {
                PlayerData.instance.SetBool(field.Key, field.Value);
            }

            var data = SceneData.instance;
            data.persistentBoolItems.RemoveAll(item => item.sceneName == _scene && _forget.Contains(item.id));
            data.persistentIntItems.RemoveAll(item => item.sceneName == _scene && _forget.Contains(item.id));
            _travelPending = true;
        }

        private void Update() {
            if (!_travelPending || !Game.InGame) {
                return;
            }

            _travelPending = false;
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = _scene,
                EntryGateName = _gate,
                EntryDelay = 0f,
                WaitForSceneTransitionCameraFade = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
        }
    }
}
