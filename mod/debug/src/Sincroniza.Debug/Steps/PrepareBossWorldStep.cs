using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps {
    /// <summary>Resets only the selected encounters in memory after HKMP has delivered its shared save.</summary>
    public sealed class PrepareBossWorldStep : IStep {
        private readonly string[] _scenes, _flags;
        private readonly Dictionary<string, int> _numbers;
        private readonly bool _server;
        private bool _done;
        private int _removed;
        public PrepareBossWorldStep(string[] scenes, string[] flags, Dictionary<string, int> numbers, bool server) {
            _scenes = scenes; _flags = flags; _numbers = numbers; _server = server;
            foreach (var flag in flags) ValidateField(flag, typeof(bool));
            foreach (var name in numbers.Keys) ValidateField(name, typeof(int));
        }
        private static void ValidateField(string name, Type expected) {
            var field = typeof(PlayerData).GetField(name);
            if (field?.FieldType != expected) throw new ScenarioException($"PlayerData.{name} must be {expected.Name}; found {field?.FieldType.Name ?? "missing"}.");
        }
        public string Description => $"prepare {_scenes.Length} encounter scenes in the {(_server ? "local and shared server" : "local")} test save";
        public void Start() { }
        public StepResult Poll() {
            if (!Game.InControl) return StepResult.Waiting(Game.Describe());
            if (!_done) {
                GameManager.instance.gameConfig.disableSaveGame = true;
                var data = SceneData.instance;
                _removed = data.persistentBoolItems.RemoveAll(item => _scenes.Contains(item.sceneName))
                    + data.persistentIntItems.RemoveAll(item => _scenes.Contains(item.sceneName));
                foreach (var flag in _flags) PlayerData.instance.SetBool(flag, false);
                foreach (var pair in _numbers) PlayerData.instance.SetInt(pair.Key, pair.Value);
                if (_server) ResetServer();
                _done = true;
            }
            return StepResult.Succeeded($"{_removed} stored entries removed in memory; saving disabled");
        }
        private static object Field(object owner, string name) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(owner);
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner, null);
        private void ResetServer() {
            var mod = ModHooks.GetMod("HKMP");
            var server = Field(Field(mod, "_gameManager"), "ServerManager");
            var save = Field(server, "ServerSaveData");
            var global = (IDictionary) Property(save, "GlobalSaveData");
            var players = (IDictionary) Property(save, "PlayerSaveData");
            var stores = new[] { global }.Concat(players.Values.Cast<IDictionary>()).ToArray();
            var mappingType = mod.GetType().Assembly.GetType("Hkmp.Game.Client.Save.SaveDataMapping", true);
            var mapping = mappingType.GetProperty("Instance").GetValue(null, null);
            foreach (var lookupName in new[] { "PersistentBoolIndices", "PersistentIntIndices" }) {
                foreach (var entry in (IEnumerable) Property(mapping, lookupName)) {
                    var key = Property(entry, "Key");
                    if (!_scenes.Contains((string) Property(key, "SceneName"))) continue;
                    var index = Property(entry, "Value");
                    foreach (var store in stores) { if (store.Contains(index)) { store.Remove(index); _removed++; } }
                }
            }
            var fields = Property(mapping, "PlayerDataIndices");
            foreach (var entry in (IEnumerable) fields) {
                var name = (string) Property(entry, "Key");
                byte[] value = _flags.Contains(name) ? new byte[] { 0 }
                    : _numbers.TryGetValue(name, out var number) ? BitConverter.GetBytes(number) : null;
                if (value == null) continue;
                var index = Property(entry, "Value");
                foreach (var store in stores) if (store.Contains(index)) store[index] = value;
            }
        }
    }
}
