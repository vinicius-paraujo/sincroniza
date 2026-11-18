using System.Collections.Generic;
using System.Linq;
using Modding;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Prepares the next save a person loads through the game's own menus, such as HKMP's multiplayer menu:
    /// saving is switched off, save fields and room memories are changed in memory, and the knight is
    /// taken to a room once it is in control.
    /// </summary>
    public sealed class NextLoadPatch : MonoBehaviour
    {
        private Dictionary<string, bool> _fields;
        private Dictionary<string, int> _numbers;
        private string _scene;
        private string[] _forget;
        private string _gate;
        private bool _travelPending;
        private int _slot;
        private float _readySince;

        public static void Arm(int slot, Dictionary<string, bool> fields, Dictionary<string, int> numbers,
            string scene, string[] forget, string gate)
        {
            var host = new GameObject("Sincroniza Debug Next Load");
            DontDestroyOnLoad(host);
            var patch = host.AddComponent<NextLoadPatch>();
            patch._slot = slot;
            patch._fields = fields;
            patch._numbers = numbers;
            patch._scene = scene;
            patch._forget = forget;
            patch._gate = gate;
            ModHooks.SavegameLoadHook += patch.OnLoaded;
        }

        private void OnLoaded(int slot)
        {
            // Only the test save is prepared; any other save is played as it is, with saving on.
            if (slot != _slot)
            {
                Modding.Logger.Log($"[Sincroniza Debug] Slot {slot} loaded; only slot {_slot} is prepared.");
                return;
            }

            ModHooks.SavegameLoadHook -= OnLoaded;
            GameManager.instance.gameConfig.disableSaveGame = true;

            foreach (var field in _fields)
            {
                PlayerData.instance.SetBool(field.Key, field.Value);
            }

            foreach (var field in _numbers)
            {
                var before = PlayerData.instance.GetInt(field.Key);
                PlayerData.instance.SetInt(field.Key, field.Value);
                Modding.Logger.Log($"[Sincroniza Debug] {field.Key}: {before} -> {PlayerData.instance.GetInt(field.Key)}.");
            }

            var data = SceneData.instance;
            var wholeArena = _forget.Contains("*");
            bool Forget(string scene, string id) => _forget.Contains(scene + "/*") || (wholeArena
                ? scene == _scene || scene == _scene + "_boss"
                : scene == _scene && _forget.Contains(id));
            data.persistentBoolItems.RemoveAll(item => Forget(item.sceneName, item.id));
            data.persistentIntItems.RemoveAll(item => Forget(item.sceneName, item.id));
            // Geo rocks keep their state in a list of their own, not among the persistent items.
            data.geoRocks.RemoveAll(item => Forget(item.sceneName, item.id));
            _travelPending = true;
        }

        private void Update()
        {
            if (!_travelPending || !Game.InControl || GameManager.instance.IsInSceneTransition)
            {
                _readySince = 0f;
                return;
            }

            // PLAYING can precede the end of the save's entry routine. Starting another load there can destroy the hero.
            if (_readySince == 0f) _readySince = Time.unscaledTime;
            if (Time.unscaledTime - _readySince < 0.25f) return;

            _travelPending = false;
            Modding.Logger.Log($"[Sincroniza Debug] Prepared room transition after stable control: {Game.Describe()}.");
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = _scene,
                EntryGateName = _gate,
                EntryDelay = 0f,
                WaitForSceneTransitionCameraFade = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
        }
    }
}
