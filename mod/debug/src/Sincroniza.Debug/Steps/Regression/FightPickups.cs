using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Items a fight waits for the knight to take before it goes on, such as the false spell Soul Master drops
/// between his phases. The game takes them through a trigger the knight's body enters, so the knight is placed
/// on each one once, as a player walking into it would be; the game then runs its own pickup.
/// </summary>
public sealed class FightPickups
{
    private readonly string[] _names;
    private readonly HashSet<int> _touched = new HashSet<int>();

    public FightPickups(string[] names)
    {
        _names = names ?? new string[0];
    }

    /// <summary>Places the knight on an active pickup not yet touched and returns true; false when there is none.</summary>
    public bool TouchNext(HeroController hero)
    {
        if (_names.Length == 0) return false;
        Collider2D pickup = Object.FindObjectsOfType<Collider2D>()
            .FirstOrDefault(collider => collider.isTrigger && collider.enabled && collider.gameObject.activeInHierarchy
                && _names.Contains(collider.gameObject.name) && !_touched.Contains(collider.gameObject.GetInstanceID()));
        if (pickup == null) return false;
        // One touch each: after the pickup the game keeps the object for its own effects, and touching it again
        // would pull the knight back while the game is moving it.
        _touched.Add(pickup.gameObject.GetInstanceID());
        Vector3 at = pickup.bounds.center;
        hero.transform.position = new Vector3(at.x, at.y, hero.transform.position.z);
        hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        return true;
    }
}
