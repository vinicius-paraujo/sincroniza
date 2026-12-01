using System.Collections.Generic;
using System.Linq;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

internal static class EnemyObservation
{
    internal static readonly Dictionary<string, int> Health = new Dictionary<string, int>();
    internal static readonly Dictionary<string, Vector3> Positions = new Dictionary<string, Vector3>();

    internal static HealthManager Find(string name) => Object.FindObjectsOfType<HealthManager>(true)
        // Boss rooms load the boss in an additive "_boss" scene next to the room itself.
        .Where(enemy => (enemy.gameObject.scene.name == Game.Scene || enemy.gameObject.scene.name == Game.Scene + "_boss")
            && (enemy.name == name || enemy.name == name + "(Clone)"))
        .OrderByDescending(enemy => enemy.gameObject.activeInHierarchy).FirstOrDefault();

    internal static string Describe(HealthManager enemy) => enemy == null ? "absent"
        : $"{enemy.name}: hp {enemy.hp}, dead {enemy.isDead}, active {enemy.gameObject.activeInHierarchy}, position {enemy.transform.position}"
            + (enemy.GetComponent<Rigidbody2D>() is Rigidbody2D body ? $", kinematic {body.isKinematic}" : "");
}

public sealed class RecordEnemyStep : IStep
{
    private readonly string _name;
    public RecordEnemyStep(string name) { _name = name; }
    public string Description => $"record enemy {_name}";
    public void Start() { }
    public StepResult Poll()
    {
        HealthManager enemy = EnemyObservation.Find(_name);
        if (!Game.InGame || enemy == null || !enemy.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for active enemy");
        EnemyObservation.Health[_name] = enemy.hp;
        EnemyObservation.Positions[_name] = enemy.transform.position;
        int geo = ReflectionHelper.GetField<HealthManager, int>(enemy, "smallGeoDrops")
            + 5 * ReflectionHelper.GetField<HealthManager, int>(enemy, "mediumGeoDrops")
            + 25 * ReflectionHelper.GetField<HealthManager, int>(enemy, "largeGeoDrops");
        return StepResult.Succeeded(EnemyObservation.Describe(enemy) + $", Geo {geo}; {HkmpMenu.Find().Synchronization}");
    }
}

public sealed class ExpectEnemyStep : IStep
{
    private readonly string _name;
    private readonly string _kind;
    private readonly int _value;
    public ExpectEnemyStep(string name, string kind, int value) { _name = name; _kind = kind; _value = value; }
    public string Description => $"expect enemy {_name}: {_kind} {_value}";
    public void Start() { }
    public StepResult Poll()
    {
        HealthManager enemy = EnemyObservation.Find(_name);
        bool matches = false;
        if (_kind == "dead") matches = enemy == null || enemy.isDead || !enemy.gameObject.activeInHierarchy;
        else if (enemy != null && enemy.gameObject.activeInHierarchy)
        {
            if (_kind == "health") matches = enemy.hp == _value;
            else if (_kind == "damage") matches = EnemyObservation.Health[_name] - enemy.hp == _value;
            // Split damage leaves fractions, so any loss proves the hit reached this copy's health.
            else if (_kind == "lower") matches = enemy.hp < EnemyObservation.Health[_name];
            else if (_kind == "moving") matches = Vector2.Distance(EnemyObservation.Positions[_name], enemy.transform.position) >= 0.3f;
            // An enemy waiting for its fight stays where it was recorded; a body that lost the floor never comes back.
            else if (_kind == "still") return Vector2.Distance(EnemyObservation.Positions[_name], enemy.transform.position) < 0.5f
                ? StepResult.Succeeded(EnemyObservation.Describe(enemy)) : StepResult.Failed(EnemyObservation.Describe(enemy));
            else return StepResult.Failed($"unknown enemy expectation {_kind}");
        }
        return matches ? StepResult.Succeeded(EnemyObservation.Describe(enemy)) : StepResult.Waiting(EnemyObservation.Describe(enemy));
    }
}

public sealed class NailStrikeStep : IStep, IForcedStep
{
    private readonly string _name, _ready;
    private float _placed;
    private bool _struck;
    /// <param name="ready">States, as machine=state separated by "|", of which the enemy must be in one before the
    /// knight is placed, for an enemy that can only be struck in some, such as a Moss Charger out of the ground.</param>
    public NailStrikeStep(string name, string ready = null)
    {
        _name = name;
        _ready = ready;
    }
    public string Description => $"strike {_name} with the native nail attack" + (_ready == null ? "" : $" once in {_ready}");
    public void Start() { }
    public StepResult Poll()
    {
        HealthManager enemy = EnemyObservation.Find(_name);
        if (!Game.InGame || enemy == null || !enemy.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for active enemy");
        if (_placed == 0 && _ready != null && !Ready(enemy.gameObject))
            return StepResult.Waiting($"waiting for {_ready}");
        HeroController hero = HeroController.instance;
        if (_placed == 0)
        {
            hero.RelinquishControl();
            hero.AffectedByGravity(false);
            hero.GetComponent<Rigidbody2D>().isKinematic = true;
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            PlayerData.instance.SetBool("isInvincible", true);
            hero.FaceRight();
            _placed = Time.unscaledTime;
        }
        // Both clients must receive the placement before the slash animation creates its hitbox.
        if (!_struck) hero.transform.position = enemy.transform.position + new Vector3(-1.5f, 0, 0);
        if (!_struck && Time.unscaledTime - _placed > 1f)
        {
            _struck = true;
            hero.RegainControl();
            hero.StartAnimationControl();
            hero.Attack(GlobalEnums.AttackDirection.normal);
        }
        return _struck && Time.unscaledTime - _placed > 2f
            ? StepResult.Succeeded(EnemyObservation.Describe(enemy)) : StepResult.Waiting("waiting for the replicated nail strike");
    }

    private bool Ready(GameObject enemy) => enemy.GetComponents<PlayMakerFSM>()
        .Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName)
        .Any(state => _ready.Split('|').Contains(state));
}

public sealed class CollectGeoStep : IStep
{
    public string Description => "collect the room's Geo through native pickup triggers";
    public void Start() { }
    public StepResult Poll()
    {
        Collider2D heroBox = HeroController.instance.GetComponentsInChildren<Collider2D>(true).First(collider => collider.CompareTag("HeroBox"));
        // Pool-owned pickups can remain in DontDestroyOnLoad while their position belongs to the current room.
        GeoControl[] coins = Object.FindObjectsOfType<GeoControl>().Where(coin => coin.GetComponent<Renderer>().enabled).ToArray();
        int value = coins.Sum(coin => coin.sizes[coin.type].value);
        foreach (GeoControl coin in coins) coin.SendMessage("OnTriggerEnter2D", heroBox);
        return StepResult.Succeeded($"native pickup: {coins.Length} coins, value {value}");
    }
}
