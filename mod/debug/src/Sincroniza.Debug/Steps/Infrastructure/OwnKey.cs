using System;
using System.Reflection;
using Modding;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Gives a test copy an HKMP key of its own for this run. Every copy on the machine reads HKMP's settings from one
/// file, so they share the player's key, and the server takes a second game with the key of a player in the
/// session for a duplicate of that player. HKMP writes its settings while the game runs, so the copy's key is
/// only kept in memory: what HKMP saves carries the key that was in the file.
/// </summary>
internal static class OwnKey
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Hook s_save;
    private static string s_savedKey;

    /// <exception cref="ScenarioException">HKMP is missing or its internals changed.</exception>
    public static void Use(string username)
    {
        IMod hkmp = ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded.");
        object settings = Field(hkmp, "_modSettings");
        PropertyInfo authKey = settings.GetType().GetProperty("AuthKey", Instance)
                               ?? throw new ScenarioException("HKMP's settings have no AuthKey.");

        if (s_save == null)
        {
            s_savedKey = (string)authKey.GetValue(settings, null);
            MethodInfo save = hkmp.GetType().GetMethod("OnSaveGlobal", Instance)
                              ?? throw new ScenarioException("HKMP has no OnSaveGlobal.");
            s_save = new Hook(save, typeof(OwnKey).GetMethod(nameof(Save), BindingFlags.Static | BindingFlags.NonPublic));
        }

        authKey.SetValue(settings, TestKeys.For(username), null);
    }

    // The hook returns a copy, so the copy's own key stays in use while the file keeps the player's key.
    private static object Save(Func<object, object> original, object hkmp)
    {
        object settings = original(hkmp);
        if (settings == null) return null;

        MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", Instance);
        object saved = clone.Invoke(settings, null);
        saved.GetType().GetProperty("AuthKey", Instance).SetValue(saved, s_savedKey, null);
        return saved;
    }

    private static object Field(object owner, string name)
    {
        for (Type type = owner.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Instance);
            if (field != null) return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {type.Name}.{name} is not set.");
        }

        throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
    }
}
