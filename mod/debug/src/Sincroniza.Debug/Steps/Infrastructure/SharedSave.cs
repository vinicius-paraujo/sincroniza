using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modding;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// The save HKMP's server shares with every player of a session. A room's state lives there besides the
/// player's own save, so a room reset only in memory comes back as the server last heard of it.
/// </summary>
internal static class SharedSave
{
    /// <summary>Removes the rooms' stored items and sets the given flags and numbers; returns how many items went.</summary>
    public static int Forget(ICollection<string> scenes, ICollection<string> flags, IDictionary<string, int> numbers, ICollection<string> trues = null)
    {
        int removed = 0;
        IMod mod = ModHooks.GetMod("HKMP");
        object server = Field(Field(mod, "_gameManager"), "ServerManager");
        object save = Field(server, "ServerSaveData");
        var global = (IDictionary)Property(save, "GlobalSaveData");
        var players = (IDictionary)Property(save, "PlayerSaveData");
        IDictionary[] stores = new[] { global }.Concat(players.Values.Cast<IDictionary>()).ToArray();
        Type mappingType = mod.GetType().Assembly.GetType("Hkmp.Game.Client.Save.SaveDataMapping", true);
        object mapping = mappingType.GetProperty("Instance").GetValue(null, null);
        foreach (string lookupName in new[] { "PersistentBoolIndices", "PersistentIntIndices" })
        {
            foreach (object entry in (IEnumerable)Property(mapping, lookupName))
            {
                object key = Property(entry, "Key");
                if (!scenes.Contains((string)Property(key, "SceneName"))) continue;
                object index = Property(entry, "Value");
                foreach (IDictionary store in stores)
                {
                    if (!store.Contains(index)) continue;
                    store.Remove(index);
                    removed++;
                }
            }
        }
        foreach (object entry in (IEnumerable)Property(mapping, "PlayerDataIndices"))
        {
            string name = (string)Property(entry, "Key");
            byte[] value = flags.Contains(name) ? new byte[] { 0 }
                : trues != null && trues.Contains(name) ? new byte[] { 1 }
                : numbers.TryGetValue(name, out int number) ? BitConverter.GetBytes(number) : null;
            if (value == null) continue;
            object index = Property(entry, "Value");
            foreach (IDictionary store in stores) if (store.Contains(index)) store[index] = value;
        }
        return removed;
    }

    private static object Field(object owner, string name) => owner.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(owner);
    private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner, null);
}
