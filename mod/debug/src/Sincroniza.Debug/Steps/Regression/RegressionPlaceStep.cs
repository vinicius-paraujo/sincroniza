using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Teleports the knight to where the game itself starts a fight: the centre of the start's trigger, which lies
/// inside the waiting area, or the centre of the area when the start has no trigger. Both players go there, the
/// first to be held by the wait and the second to be counted, since the area can span floors that do not count. Every spot comes from the room's own colliders, read
/// now, so no point is kept in a file. How the knight crosses the room is not what the regression measures.
/// </summary>
public sealed class RegressionPlaceStep : IStep
{
    private const float Settle = 1f;
    private readonly string _fight;
    private readonly bool _first;
    private readonly string _trigger;
    private readonly float _shiftX;
    private const float TriggerMargin = 0.6f;
    private bool _placed;
    private float _since;

    /// <param name="fight">The fight's id in the mod's fight data.</param>
    /// <param name="role">"start" for the start's trigger, "area" for the waiting area.</param>
    /// <param name="trigger">A start trigger the fight data does not name, declared in the fight's file.</param>
    /// <param name="shiftX">How far to the side of that spot the knight stands, for a fight whose enemies appear right
    /// beside it and would move away from a knight that close, as a sentry stepping out through a closing gate.</param>
    public RegressionPlaceStep(string fight, string role, string trigger = null, float shiftX = 0f)
    {
        _fight = fight; _first = role == "start"; _trigger = trigger; _shiftX = shiftX;
    }

    public string Description => $"teleport the knight, as the {(_first ? "first" : "second")} player, to the start of {_fight}";

    public void Start() { }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero == null || !_placed && !Game.InControl) return StepResult.Waiting(Game.Describe());
        if (!_placed)
        {
            BossFight data = EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == _fight);
            Rect? area = data?.WaitGate == null ? null : WaitGate.Area(data.WaitGate);
            if (area == null) return StepResult.Failed($"{_fight} has no waiting area in this room");
            Bounds? trigger = Trigger(data, _trigger, area.Value);
            Vector2 centre = trigger?.center ?? area.Value.center;
            float reach = trigger?.extents.y + 2f ?? area.Value.height / 2f;
            // The knight stays inside the start's trigger, which is what holds it waiting.
            float x = trigger == null ? centre.x + _shiftX
                : Mathf.Clamp(centre.x + _shiftX, trigger.Value.min.x + TriggerMargin, trigger.Value.max.x - TriggerMargin);
            Vector2? spot = Free(x, centre.y, reach, hero);
            if (spot == null) return StepResult.Failed($"no free spot in the column at {centre}");
            hero.transform.position = new Vector3(spot.Value.x, spot.Value.y, hero.transform.position.z);
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            // Moved by hand, the knight still believes it stands where it was and would float instead of falling.
            hero.cState.onGround = false;
            hero.AffectedByGravity(true);
            _placed = true;
            return StepResult.Waiting($"teleported to {spot.Value}");
        }
        _since += Time.deltaTime;
        return _since < Settle || !hero.cState.onGround ? StepResult.Waiting("landing")
            : StepResult.Succeeded($"standing at {(Vector2)hero.transform.position}");
    }

    // The start's own trigger, or the trigger its sensor names, as the fight data declares it. A room can hold
    // several triggers of that name, one per enemy, so the one under the start's object comes first, then one
    // that reaches into the waiting area.
    private static Bounds? Trigger(BossFight data, string declared, Rect area)
    {
        System.Collections.Generic.IEnumerable<(string owner, string name)> pairs = string.IsNullOrEmpty(declared)
            ? data.Starts.Select(start => (owner: start.Object, name: string.IsNullOrEmpty(start.Sensor) ? start.Object : start.Sensor))
            : new[] { (owner: (string)null, name: declared) };
        foreach ((string owner, string name) in pairs)
        {
            Collider2D[] boxes = Resources.FindObjectsOfTypeAll<Collider2D>()
                .Where(c => c.isTrigger && c.gameObject.name == name && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy).ToArray();
            Collider2D box = boxes.FirstOrDefault(c => owner != null && Under(c.transform, owner))
                ?? boxes.FirstOrDefault(c => area.Overlaps(new Rect(c.bounds.min, c.bounds.size)));
            if (box != null) return box.bounds;
        }
        return null;
    }

    private static bool Under(Transform child, string owner)
    {
        for (Transform at = child; at != null; at = at.parent)
        {
            if (at.name == owner) return true;
        }
        return false;
    }

    // A centre can fall inside a block of the room, so the nearest free spot of its column is used, up first.
    private static Vector2? Free(float x, float y, float reach, HeroController hero)
    {
        Vector2 size = hero.GetComponent<Collider2D>().bounds.size;
        int terrain = LayerMask.GetMask("Terrain");
        for (float offset = 0f; offset <= reach; offset += 0.5f)
        {
            foreach (float at in new[] { y + offset, y - offset })
            {
                if (Physics2D.OverlapBox(new Vector2(x, at), size, 0f, terrain) == null) return new Vector2(x, at);
            }
        }
        return null;
    }
}
