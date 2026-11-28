using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// The parts of a fight's room that its test placements are chosen from: the waiting area, the triggers of its
/// starts, and every floor inside the area where the knight fits standing.
/// </summary>
internal static class FightRoom
{
    public static BossFight Fight(string id) => EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == id);

    public static Rect? Area(BossFight fight) => fight?.WaitGate == null ? null : WaitGate.Area(fight.WaitGate);

    /// <summary>
    /// The trigger areas that start the fight. A start whose sensor is not in the fight's data, such as a boss woken by
    /// a child trigger, is surveyed at the trigger the test names instead.
    /// </summary>
    public static IEnumerable<Bounds> Triggers(BossFight fight, string named = null)
    {
        IEnumerable<string> names = named != null ? new[] { named }
            : fight.Starts.Select(start => string.IsNullOrEmpty(start.Sensor) ? start.Object : start.Sensor);
        foreach (string name in names)
        {
            foreach (Collider2D box in Resources.FindObjectsOfTypeAll<Collider2D>()
                         .Where(c => c.isTrigger && c.gameObject.name == name && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy))
                yield return box.bounds;
        }
    }

    public static bool Inside(Rect area, Vector2 point) => area.Contains(point);
}

/// <summary>
/// Writes the waiting area, the start triggers and the standing floors of a fight's room, the survey its test
/// placements are chosen from and checked against outside the game.
/// </summary>
public sealed class SurveyFightStep : IStep
{
    private const float Column = 0.5f;
    private readonly string _folder;
    private readonly string _fight;
    private readonly string _trigger;

    public SurveyFightStep(string folder, string fight, string trigger) { _folder = folder; _fight = fight; _trigger = trigger; }

    public string Description => $"survey the room of {_fight}";
    public void Start() { }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
        BossFight fight = FightRoom.Fight(_fight);
        Rect? found = FightRoom.Area(fight);
        if (found == null) return StepResult.Waiting($"{_fight} has no waiting area in this room yet");
        Rect area = found.Value;
        Vector2 size = hero.GetComponent<Collider2D>().bounds.size;
        int terrain = LayerMask.GetMask("Terrain");
        var floors = new List<object>();
        for (float x = area.xMin + Column / 2f; x < area.xMax; x += Column)
        {
            float y = area.yMax;
            while (y > area.yMin)
            {
                RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, y), Vector2.down, y - area.yMin, terrain);
                if (hit.collider == null) break;
                // A ray that starts inside a block hits at once; the search goes on below that block.
                if (hit.distance > 0f)
                {
                    var stand = new Vector2(x, hit.point.y + size.y / 2f + 0.05f);
                    if (Physics2D.OverlapBox(stand, size * 0.95f, 0f, terrain) == null) floors.Add(new { x, y = stand.y });
                }
                y = hit.point.y - 0.25f;
            }
        }

        var triggers = FightRoom.Triggers(fight, _trigger).Select(b => new { left = b.min.x, right = b.max.x, bottom = b.min.y, top = b.max.y }).ToList();
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, $"room-{_fight}.json");
        File.WriteAllText(file, JsonConvert.SerializeObject(new
        {
            fight = _fight,
            scene = Game.Scene,
            areaArrival = fight.AreaArrival,
            area = new { left = area.xMin, right = area.xMax, bottom = area.yMin, top = area.yMax },
            triggers,
            floors,
        }, Formatting.Indented));
        return StepResult.Succeeded($"{floors.Count} floor spots, {triggers.Count} triggers in {file}");
    }
}

/// <summary>
/// Puts the knight on a declared point of the room and lets it settle. The point was chosen on a floor, so the
/// step fails when the knight ends anywhere else: the declaration no longer matches the room.
/// </summary>
public sealed class PlaceAtStep : IStep
{
    private const float Settle = 1f;
    private const float Tolerance = 1f;
    private readonly Vector2 _point;
    private bool _placed;
    private float _since;

    public PlaceAtStep(float x, float y) { _point = new Vector2(x, y); }

    public string Description => $"place the knight at {_point}";
    public void Start() { }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero == null || !_placed && !Game.InControl) return StepResult.Waiting(Game.Describe());
        if (!_placed)
        {
            hero.transform.position = new Vector3(_point.x, _point.y, hero.transform.position.z);
            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
            // Moved by hand, the knight still believes it stands where it was and would float instead of falling.
            hero.cState.onGround = false;
            hero.AffectedByGravity(true);
            _placed = true;
            return StepResult.Waiting("placed");
        }
        _since += Time.deltaTime;
        if (_since < Settle || !hero.cState.onGround) return StepResult.Waiting($"settling at {(Vector2)hero.transform.position}");
        Vector2 at = hero.transform.position;
        return Vector2.Distance(at, _point) <= Tolerance
            ? StepResult.Succeeded($"standing at {at}")
            : StepResult.Failed($"declared {_point}, settled at {at}");
    }
}

/// <summary>
/// Fails unless the knight is inside the fight's waiting area, the place a released fight is fought in. A fight
/// without an area is started at an object, so the knight must instead be within reach of that object.
/// </summary>
public sealed class ExpectInFightAreaStep : IStep
{
    private readonly string _fight;
    private readonly string _near;
    private readonly float _within;
    public ExpectInFightAreaStep(string fight, string near, float within) { _fight = fight; _near = near; _within = within; }
    public string Description => _near == null ? $"expect the knight inside the area of {_fight}" : $"expect the knight within {_within} of {_near}";
    public void Start() { }

    public StepResult Poll()
    {
        Vector2 at = HeroController.instance.transform.position;
        if (_near != null) return Near(at);
        Rect? area = FightRoom.Area(FightRoom.Fight(_fight));
        if (area == null) return StepResult.Failed($"{_fight} has no area in {Game.Scene}");
        string detail = $"knight at {at}, area {area.Value}";
        return FightRoom.Inside(area.Value, at) ? StepResult.Succeeded(detail) : StepResult.Failed("outside: " + detail);
    }

    private StepResult Near(Vector2 at)
    {
        GameObject target = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(o => (o.name == _near || o.name == _near + "(Clone)") && o.scene.IsValid())
            .OrderByDescending(o => o.activeInHierarchy).FirstOrDefault();
        Vector2 position;
        if (target != null) position = target.transform.position;
        else if (!PlacedObjects.TryGet(_near, out position)) return StepResult.Failed($"{_near} is not in {Game.Scene}");
        float distance = Vector2.Distance(at, position);
        string where = target != null ? "at" : "placed beside at";
        string detail = $"knight at {at}, {distance:F2} from {_near} {where} {position}";
        return distance <= _within ? StepResult.Succeeded(detail) : StepResult.Failed("too far: " + detail);
    }
}
