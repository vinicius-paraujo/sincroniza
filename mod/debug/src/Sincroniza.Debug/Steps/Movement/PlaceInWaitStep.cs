using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Puts the knight at the centre of the fight's waiting area, across and up, or at the nearest free spot of that
/// column when the centre is inside a block, and lets it fall to the floor. Where the fight starts only inside the
/// trigger of its start, and the centre lies outside it, the knight is put under that trigger instead. The step
/// succeeds once the fight's wait holds the knight. How the knight crosses the room is not what is tested.
/// </summary>
public sealed class PlaceInWaitStep : IStep
{
    private const float Settle = 3f;
    private readonly string _fight;
    private BossFight _data;
    private int _placements;
    private float _since;

    public PlaceInWaitStep(string fight) { _fight = fight; }

    public string Description => $"place the knight in {_fight}'s waiting area until the wait holds it";

    public void Start() { }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero == null || !Game.InControl && _placements == 0) return StepResult.Waiting(Game.Describe());
        if (BarrierProbe.Client?.WaitingAt == _fight) return StepResult.Succeeded($"held by the wait at {hero.transform.position} after {_placements} placement(s)");
        if (_placements == 0)
        {
            _data = EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == _fight);
            Rect? area = _data?.WaitGate == null ? null : WaitGate.Area(_data.WaitGate);
            if (area == null) return StepResult.Failed($"{_fight} has no waiting area in this room");
            Vector2? spot = Free(area.Value.center.x, area.Value.center.y, area.Value.height / 2f, hero);
            if (spot == null) return StepResult.Failed($"{_fight}'s waiting area has no free spot in its middle column");
            return Put(hero, spot.Value, "centre of the waiting area");
        }
        _since += Time.deltaTime;
        if (_since < Settle || !hero.cState.onGround) return StepResult.Waiting($"waiting for the wait after placement {_placements}");
        if (_placements > 1) return StepResult.Failed($"the wait did not hold the knight at {hero.transform.position}");
        // The centre was outside the start's trigger, so the knight goes where the start looks for it.
        Bounds? trigger = Trigger();
        if (trigger == null) return StepResult.Failed($"the wait did not hold the knight, and the start of {_fight} has no trigger to stand in");
        Vector2? under = Free(trigger.Value.center.x, trigger.Value.center.y, trigger.Value.extents.y + 2f, hero);
        return under == null ? StepResult.Failed("no free spot inside the start's trigger") : Put(hero, under.Value, "start trigger");
    }

    private StepResult Put(HeroController hero, Vector2 at, string where)
    {
        _placements++;
        _since = 0f;
        hero.transform.position = new Vector3(at.x, at.y, hero.transform.position.z);
        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
        if (body != null) body.velocity = Vector2.zero;
        // Moved by hand, the knight still believes it stands where it was and would float instead of falling.
        hero.cState.onGround = false;
        hero.AffectedByGravity(true);
        return StepResult.Waiting($"placed at the {where}, {at}");
    }

    private Bounds? Trigger()
    {
        foreach (FightStart start in _data.Starts)
        {
            string name = string.IsNullOrEmpty(start.Sensor) ? start.Object : start.Sensor;
            Collider2D box = Resources.FindObjectsOfTypeAll<Collider2D>()
                .FirstOrDefault(c => c.isTrigger && c.gameObject.name == name && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy);
            if (box != null) return box.bounds;
        }
        return null;
    }

    // A point can fall inside a block of the room, so the nearest free spot of its column is used, up first.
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
