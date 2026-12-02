using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// The parts of a fight's room that its test placements are checked against: the fight and its waiting area.
/// </summary>
internal static class FightRoom
{
    public static BossFight Fight(string id) => EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == id);

    public static Rect? Area(BossFight fight) => fight?.WaitGate == null ? null : WaitGate.Area(fight.WaitGate);

    public static bool Inside(Rect area, Vector2 point) => area.Contains(point);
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
