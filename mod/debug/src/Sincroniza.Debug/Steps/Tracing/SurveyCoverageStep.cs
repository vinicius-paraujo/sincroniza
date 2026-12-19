using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hkmp.Api.Client;
using HutongGames.PlayMaker;
using Sincroniza.Client.Bosses.Targeting;
using Sincroniza.Client.Session;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Hitboxes;
using Sincroniza.Debug.Core.Survey;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes one line per enemy of the room to <c>coverage/&lt;scene&gt;-&lt;copy&gt;.jsonl</c>: its family, whether
/// HKMP tracks it, its role on this copy and the knight it aims at. The room is read as the hitbox outlines read
/// it, so what is drawn and what is written always agree.
/// </summary>
/// <remarks>
/// With <c>policy</c>, each enemy of the machine variable family that decides on this copy is also checked against
/// the target policy. Enemies choose again every half second and move meanwhile, so the room is read again until
/// none breaks the policy or the time runs out; the step then fails, naming each one that still does.
/// </remarks>
public sealed class SurveyCoverageStep : IStep
{
    private readonly string _folder, _copy, _phase;
    private readonly bool _policy;
    private readonly float _within;
    private readonly string[] _registered;
    private float _deadline;

    /// <param name="registered">Kinds of enemy that must be in the room and replicated, each body of them.</param>
    public SurveyCoverageStep(string folder, string copy, string phase = null, bool policy = false, float within = 3f,
        string[] registered = null)
    {
        _registered = registered ?? new string[0];
        _folder = folder;
        _copy = copy;
        _phase = phase;
        _policy = policy;
        _within = within;
    }

    public string Description => $"survey enemy coverage ({_copy}{(_phase == null ? "" : ", " + _phase)}{(_policy ? ", target policy" : "")})";
    public void Start() => _deadline = Time.unscaledTime + _within;

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        var room = RoomReading.Take();
        TargetPlayers players = _policy ? PlayersOf() : null;
        if (_policy && players == null) return StepResult.Waiting("waiting for the session");
        var rows = room.Enemies.Select(enemy => Row(room, enemy, players)).Where(row => row != null).ToList();
        var wrong = rows.Where(row => row.Policy == "wrong").ToList();
        if (wrong.Count > 0 && Time.unscaledTime < _deadline) return StepResult.Waiting($"{wrong.Count} enemies off the policy");
        string folder = Path.Combine(_folder, "coverage");
        Directory.CreateDirectory(folder);
        string suffix = _phase == null ? "" : "-" + _phase;
        File.WriteAllLines(Path.Combine(folder, $"{Game.Scene}-{_copy}{suffix}.jsonl"), rows.Select(row => row.ToJson()));
        string families = string.Join(", ", rows.GroupBy(row => row.Family).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}"));
        string roles = string.Join(", ", rows.GroupBy(row => row.Role).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}"));
        string summary = $"{rows.Count} enemies in {Game.Scene}, scene host {room.SceneHost}; {families}; {roles}";
        string unregistered = Unregistered(rows);
        if (unregistered != null) return StepResult.Failed($"{summary}; {unregistered}");
        if (!_policy) return StepResult.Succeeded(summary);
        string verdicts = string.Join(", ", rows.Where(row => row.Policy != null).GroupBy(row => row.Policy).OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {group.Count()}"));
        if (wrong.Count == 0) return StepResult.Succeeded($"{summary}; policy {verdicts}");
        return StepResult.Failed($"{summary}; policy {verdicts}; off the policy: " +
            string.Join(", ", wrong.Select(row => $"{row.Name} aims at {row.Aim}, nearest {row.Nearest}")));
    }

    // A kind absent from the room proves nothing about the registry, so it fails as well.
    private string Unregistered(List<CoverageRow> rows)
    {
        var absent = _registered.Where(kind => rows.All(row => row.Kind != kind)).ToList();
        var untracked = rows.Where(row => _registered.Contains(row.Kind) && !row.Registered).Select(row => row.Name).ToList();
        if (absent.Count == 0 && untracked.Count == 0) return null;
        return string.Join("; ", new[]
        {
            absent.Count == 0 ? null : "absent: " + string.Join(", ", absent),
            untracked.Count == 0 ? null : "not replicated: " + string.Join(", ", untracked),
        }.Where(part => part != null));
    }

    private static TargetPlayers PlayersOf()
    {
        IClientManager manager = HkmpMenu.Find()?.ClientManager;
        CombatPlayers combat = Object.FindObjectOfType<CombatPlayers>();
        return manager == null || combat == null ? null : new TargetPlayers(manager, combat);
    }

    // A body whose machines are all off, or that is itself inactive, has not entered a state since the room loaded,
    // so its machines are not bound yet and it has chosen nothing.
    private static bool Dormant(GameObject body) =>
        body == null || !body.activeInHierarchy || !body.GetComponents<PlayMakerFSM>().Any(fsm => fsm.enabled);

    // Once the targeting is installed, the actions refer to its own variable instead of the knight's, so a machine
    // already bound no longer shows the knight's names and is recognised by that variable.
    private static bool AimsByVariable(PlayMakerFSM fsm) =>
        fsm.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName) != null || OrdinaryEnemyTarget.Describe(fsm) != null;

    private CoverageRow Row(RoomReading room, EnemyReading enemy, TargetPlayers players)
    {
        // The original holds the game's own setup; once it is destroyed only the replica is left to read.
        GameObject body = enemy.Original != null ? enemy.Original : enemy.Replica;
        // Arena controllers and gates are entities too, but they are no enemies to survey.
        if (body == null || body.GetComponent<HealthManager>() == null) return null;
        // HKMP makes the replica as a copy of the original, so its clone suffix says nothing about the enemy.
        string name = enemy.Original != null ? body.name : EnemyFamilies.WithoutCloneSuffix(body.name);
        var traits = new EnemyTraits
        {
            Name = name,
            Registered = enemy.Id != null,
            AimsByVariable = body.GetComponents<PlayMakerFSM>().Any(AimsByVariable),
            HasAlertRange = body.GetComponentsInChildren<AlertRange>(true).Length > 0,
            Components = body.GetComponents<MonoBehaviour>().Where(component => component != null).Select(component => component.GetType().Name).ToList(),
        };
        var row = new CoverageRow
        {
            Scene = Game.Scene,
            Copy = _copy,
            SceneHost = room.SceneHost,
            Name = name,
            Id = enemy.Id,
            Family = EnemyFamilies.Classify(traits).ToString(),
            Registered = traits.Registered,
            Role = enemy.Role.ToString(),
            // Only where the machines decide here; a replica's choice is the scene host's and is read there.
            Aim = RoomReading.DecidesHere(enemy.Role) ? room.NameOf(enemy.Aim) : null,
            AimsByVariable = traits.AimsByVariable,
            HasAlertRange = traits.HasAlertRange,
            KnightComponents = EnemyFamilies.KnightReadingComponentsOf(traits).ToList(),
            Active = enemy.Running != null && enemy.Running.activeInHierarchy,
        };
        if (players != null && row.Family == nameof(EnemyFamily.MachineVariable) && RoomReading.DecidesHere(enemy.Role))
        {
            if (Dormant(enemy.Running))
            {
                row.Policy = "dormant";
            }
            else
            {
                Vector2 origin = enemy.Running.transform.position;
                row.Nearest = room.NameOf(players.Nearest(origin));
                row.Policy = players.Keeps(origin, enemy.Aim) ? "kept" : "wrong";
            }
        }
        return row;
    }
}
