using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modding;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// The save HKMP's server shares with every player of a session. A room's state lives there besides the
    /// player's own save, so a room reset only in memory comes back as the server last heard of it.
    /// </summary>
    internal static class SharedSave
    {
        /// <summary>Removes the rooms' stored items and sets the given flags and numbers; returns how many items went.</summary>
        public static int Forget(ICollection<string> scenes, ICollection<string> flags, IDictionary<string, int> numbers, ICollection<string> trues = null)
        {
            var removed = 0;
            var mod = ModHooks.GetMod("HKMP");
            var server = Field(Field(mod, "_gameManager"), "ServerManager");
            var save = Field(server, "ServerSaveData");
            var global = (IDictionary)Property(save, "GlobalSaveData");
            var players = (IDictionary)Property(save, "PlayerSaveData");
            var stores = new[] { global }.Concat(players.Values.Cast<IDictionary>()).ToArray();
            var mappingType = mod.GetType().Assembly.GetType("Hkmp.Game.Client.Save.SaveDataMapping", true);
            var mapping = mappingType.GetProperty("Instance").GetValue(null, null);
            foreach (var lookupName in new[] { "PersistentBoolIndices", "PersistentIntIndices" })
            {
                foreach (var entry in (IEnumerable)Property(mapping, lookupName))
                {
                    var key = Property(entry, "Key");
                    if (!scenes.Contains((string)Property(key, "SceneName"))) continue;
                    var index = Property(entry, "Value");
                    foreach (var store in stores)
                    {
                        if (!store.Contains(index)) continue;
                        store.Remove(index);
                        removed++;
                    }
                }
            }
            foreach (var entry in (IEnumerable)Property(mapping, "PlayerDataIndices"))
            {
                var name = (string)Property(entry, "Key");
                byte[] value = flags.Contains(name) ? new byte[] { 0 }
                    : trues != null && trues.Contains(name) ? new byte[] { 1 }
                    : numbers.TryGetValue(name, out var number) ? BitConverter.GetBytes(number) : null;
                if (value == null) continue;
                var index = Property(entry, "Value");
                foreach (var store in stores) if (store.Contains(index)) store[index] = value;
            }
            return removed;
        }

        private static object Field(object owner, string name) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(owner);
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner, null);
    }
}
