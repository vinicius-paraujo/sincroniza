using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Resets only the selected encounters in memory after HKMP has delivered its shared save.</summary>
    public sealed class PrepareBossWorldStep : IStep
    {
        private readonly string[] _scenes, _flags;
        private readonly Dictionary<string, int> _numbers;
        private readonly bool _server;
        private bool _done;
        private int _removed;
        public PrepareBossWorldStep(string[] scenes, string[] flags, Dictionary<string, int> numbers, bool server)
        {
            _scenes = scenes; _flags = flags; _numbers = numbers; _server = server;
            foreach (var flag in flags) ValidateField(flag, typeof(bool));
            foreach (var name in numbers.Keys) ValidateField(name, typeof(int));
        }
        private static void ValidateField(string name, Type expected)
        {
            var field = typeof(PlayerData).GetField(name);
            if (field?.FieldType != expected) throw new ScenarioException($"PlayerData.{name} must be {expected.Name}; found {field?.FieldType.Name ?? "missing"}.");
        }
        public string Description => $"prepare {_scenes.Length} encounter scenes in the {(_server ? "local and shared server" : "local")} test save";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InControl) return StepResult.Waiting(Game.Describe());
            if (!_done)
            {
                GameManager.instance.gameConfig.disableSaveGame = true;
                var data = SceneData.instance;
                _removed = data.persistentBoolItems.RemoveAll(item => _scenes.Contains(item.sceneName))
                    + data.persistentIntItems.RemoveAll(item => _scenes.Contains(item.sceneName));
                foreach (var flag in _flags) PlayerData.instance.SetBool(flag, false);
                foreach (var pair in _numbers) PlayerData.instance.SetInt(pair.Key, pair.Value);
                if (_server) _removed += SharedSave.Forget(_scenes, _flags, _numbers);
                _done = true;
            }
            return StepResult.Succeeded($"{_removed} stored entries removed in memory; saving disabled");
        }
    }
}
