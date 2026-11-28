using System.Collections.Generic;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Where the objects a knight was placed beside stood. A start object can leave the room once used, such as a
/// challenge prompt removed when the fight begins, and the knight is still measured from where it was.
/// </summary>
public static class PlacedObjects
{
    private static readonly Dictionary<string, Vector2> Positions = new Dictionary<string, Vector2>();

    public static void Remember(string name, Vector2 position) => Positions[name] = position;

    public static bool TryGet(string name, out Vector2 position) => Positions.TryGetValue(name, out position);
}
