using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Puts the knight beside an object of the room, on the floor under it, so a fight that starts at its boss, such as
/// a dream warrior's, starts there without crossing the room. An object's own collider can hang in the air or reach
/// past the room's edge, so only its position across is used, and the floor is found below it.
/// </summary>
public sealed class PlaceNearStep : IStep
{
    private const float Beside = 1.5f;
    private readonly string _object;
    private readonly float _beside;
    private bool _placed;
    private float _since;

    public PlaceNearStep(string obj, float beside = Beside) { _object = obj; _beside = beside; }

    public string Description => $"place the knight {_beside} across from {_object}";

    public void Start() { }

    public StepResult Poll()
    {
        HeroController hero = HeroController.instance;
        if (hero == null || !Game.InControl && !_placed) return StepResult.Waiting(Game.Describe());
        if (!_placed)
        {
            GameObject target = Resources.FindObjectsOfTypeAll<Transform>()
                .Where(t => t.name == _object && t.gameObject.scene.IsValid())
                // A client keeps the room's own copy of a synchronised enemy switched off; its place is still the enemy's.
                .OrderByDescending(t => t.gameObject.activeInHierarchy).FirstOrDefault()?.gameObject;
            if (target == null) return StepResult.Waiting($"waiting for {_object}");
            Vector2 from = (Vector2)target.transform.position + Vector2.right * _beside;
            RaycastHit2D floor = Physics2D.Raycast(from + Vector2.up * 2f, Vector2.down, 60f, LayerMask.GetMask("Terrain"));
            if (floor.collider == null) return StepResult.Failed($"no floor under {_object} at x {from.x:F1}");
            _placed = true;
            PlacedObjects.Remember(_object, target.transform.position);
            hero.transform.position = new Vector3(from.x, floor.point.y + 1.5f, hero.transform.position.z);
            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
            // Moved by hand, the knight still believes it stands where it was and would float instead of falling.
            hero.cState.onGround = false;
            hero.AffectedByGravity(true);
            return StepResult.Waiting("placed");
        }
        _since += Time.deltaTime;
        return _since > 0.5f && hero.cState.onGround ? StepResult.Succeeded($"standing at {hero.transform.position}") : StepResult.Waiting("falling");
    }
}
