using System.Linq;
using Hkmp.Api.Client;
using HutongGames.PlayMaker;
using Sincroniza.Client.Bosses.Targeting;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Waits until an ordinary enemy run here chases the expected knight, then requires it to keep chasing that knight
/// for the given time.
/// </summary>
/// <remarks>
/// Only the scene host runs the original, so the step waits for this client to host the room. The target is read
/// from the variable the mod chooses into, without entering any state, so the enemy behaves as in normal play.
/// </remarks>
public sealed class ExpectEnemyTargetStep : IStep
{
    private readonly string _enemy;
    private readonly string _expected;
    private readonly float _hold;
    private readonly float _within;
    private float _heldSince = -1;
    private float _hostSince = -1;

    /// <param name="within">When positive, the step must start before this client hosts the room, and the expected
    /// target must hold from at most this many seconds after it takes the room; any other target past that fails.</param>
    public ExpectEnemyTargetStep(string enemy, string expected, float hold, float within = 0)
    {
        _enemy = enemy;
        _expected = expected;
        _hold = hold;
        _within = within;
    }

    public string Description => $"expect {_enemy} to chase the {_expected} knight for {_hold} s";

    private bool _hostedAtStart;

    public void Start() => _hostedAtStart = _within > 0 && HkmpMenu.Find().ClientManager.IsSceneHost;

    public StepResult Poll()
    {
        IClientManager manager = HkmpMenu.Find().ClientManager;
        // The time since the take-over is only known when the step saw it happen.
        if (_hostedAtStart) return StepResult.Failed("the check must start before this client takes the room");
        if (!manager.IsSceneHost)
        {
            if (_hostSince >= 0) return StepResult.Failed("this client lost the room during the check");
            return Reset("this client does not host the room");
        }
        if (_hostSince < 0) _hostSince = Time.unscaledTime;
        float sinceTakeOver = Time.unscaledTime - _hostSince;

        PlayMakerFSM machine = Object.FindObjectsOfType<PlayMakerFSM>()
            .FirstOrDefault(fsm => fsm.gameObject.name == _enemy && fsm.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName) != null);
        if (machine == null) return Reset($"{_enemy} has no target variable yet");
        FsmGameObject target = machine.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName);

        GameObject expected = _expected == "local" ? HeroController.instance.gameObject
            : manager.Players.FirstOrDefault(player => player.IsInLocalScene)?.PlayerObject;
        if (target.Value != expected)
        {
            if (_within > 0 && sinceTakeOver > _within)
            {
                return StepResult.Failed($"target {Name(target.Value)} {sinceTakeOver:0.00} s after taking the room, expected {Name(expected)}");
            }
            return Reset($"target {Name(target.Value)}, expected {Name(expected)}; {Where(machine, expected)}");
        }

        if (_heldSince < 0) _heldSince = Time.unscaledTime;
        float held = Time.unscaledTime - _heldSince;
        return held >= _hold
            ? StepResult.Succeeded($"{_enemy} chased {Name(expected)} for {held:0.0} s")
            : StepResult.Waiting($"{_enemy} chases {Name(expected)} for {held:0.0} s");
    }

    // The hold restarts whenever the target differs, so a single switch inside the window fails the hold.
    private StepResult Reset(string reason)
    {
        _heldSince = -1;
        return StepResult.Waiting(reason);
    }

    // Where the enemy and the knights are, and what its machine is doing, so a wrong target can be explained.
    private string Where(PlayMakerFSM machine, GameObject expected)
    {
        Vector2 enemy = machine.transform.position;
        GameObject other = HkmpMenu.Find().ClientManager.Players.FirstOrDefault(player => player.IsInLocalScene)?.PlayerObject;
        string Distance(GameObject knight) => knight == null ? "absent" : $"{Vector2.Distance(enemy, knight.transform.position):0.0}";
        return $"{machine.FsmName} in {machine.ActiveStateName}, enabled {machine.enabled}; enemy {Format.Position(machine.transform.position)}, " +
            $"local {Distance(HeroController.instance.gameObject)}, remote {Distance(other)} away";
    }

    private static string Name(GameObject knight) => knight == null ? "none"
        : knight == HeroController.instance.gameObject ? "the local knight" : knight.name;
}
