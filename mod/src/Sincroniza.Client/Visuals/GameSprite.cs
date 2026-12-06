using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Finds a sprite the game already loaded, by name. The mod draws with the game's own art without shipping it, so
/// a sprite that is not loaded yet is looked up again on the next call.
/// </summary>
internal static class GameSprite
{
    private static readonly Dictionary<string, Sprite> Found = new Dictionary<string, Sprite>();

    /// <returns>The sprite, or null when the game has not loaded it.</returns>
    public static Sprite Find(string name)
    {
        if (Found.TryGetValue(name, out Sprite cached) && cached) return cached;
        Sprite sprite = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == name);
        if (sprite) Found[name] = sprite;
        return sprite;
    }
}
