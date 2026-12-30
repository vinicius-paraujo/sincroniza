using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses;

public sealed class FightEndObserver
{
    private const float NativeEndSeconds = 1.5f;
    private readonly FightClient _fight;
    private readonly ILog _log;
    private readonly Func<bool> _isSceneHost;
    // The bosses already defeated in each fight, by its instance; rooms can have fights at the same time.
    private readonly Dictionary<uint, HashSet<string>> _defeated = new Dictionary<uint, HashSet<string>>();
    private Hook _stateHook;

    public FightEndObserver(FightClient fight, Func<bool> isSceneHost, ILog log)
    {
        _fight = fight; _isSceneHost = isSceneHost; _log = log;
    }

    public void Register()
    {
        // Every death is announced too; a fight's defeated bosses are only forgotten with its end.
        _fight.Changed += state =>
        {
            if (state.Victory) FollowVictory(state);
            if (!state.Active) _defeated.Remove(state.Instance);
        };
        try
        {
            // Observing entry preserves the game's actions and HKMP's action indexes, including transient end states.
            _stateHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>)EnterState);
        }
        catch (Exception e)
        {
            _log.Error($"Fight end state observation unavailable: {e}");
        }
        _fight.BossDied += BossDied;
    }

    private void EnterState(Action<FsmState> original, FsmState state)
    {
        try
        {
            FightEnd end = _fight.Describe(_fight.Here)?.End;
            if (end != null && end.Kind == FightEndKind.FsmState && state.Fsm.Owner != null
                && Matches(state.Fsm.GameObjectName, end.Object) && state.Fsm.Name == end.Fsm && state.Name == end.State)
            {
                // The previous state tells a native victory from a jump caused by a restored or replayed state.
                _log.Info($"Fight {_fight.State.FightId}: end state {end.Object} / {end.Fsm} / {end.State} entered from {state.Fsm.PreviousActiveState?.Name ?? "none"}.");
                _fight.ReportEnd();
            }
        }
        catch (Exception e)
        {
            _log.Error($"Fight end observation failed: {e}");
        }
        original(state);
    }

    // The deaths come from the server's record, not from this copy's Die: a new scene host takes a dead boss over
    // without dying it again, and a replica can die locally without the death being accepted.
    private void BossDied(Sincroniza.Protocol.BossDeathPacket death)
    {
        try
        {
            BossFight fight = _fight.Describe(_fight.In(death.Scene));
            if (fight?.End == null) return;
            string boss = fight.Bosses.FirstOrDefault(expected => Matches(death.EntityName, expected));
            if (boss == null) return;
            if (!_defeated.TryGetValue(death.Instance, out HashSet<string> defeated)) _defeated[death.Instance] = defeated = new HashSet<string>();
            defeated.Add(boss);
            // Only a player in the room can tell its fight ended.
            if (defeated.Count != fight.Bosses.Count || _fight.Here?.Instance != death.Instance) return;
            if (fight.End.Kind == FightEndKind.BossesDefeated) _fight.ReportEnd();
            else GameManager.instance.StartCoroutine(FinishEncounter(fight.End, death.Instance));
        }
        catch (Exception e)
        {
            _log.Error($"Boss defeat observation failed: {e}");
        }
    }

    // A player who takes the room over mid-fight may hold an encounter FSM that never started, because the start
    // happened on the previous host. It then counts no deaths, so the room would never reach its end state.
    // Only that case is finished here. Where the FSM did start, the game's own end runs, however long the boss's
    // death takes; a player who does not host the room, whose FSM is held at its start, follows the victory the
    // server announces instead, so it does not end ahead of the room.
    private IEnumerator FinishEncounter(FightEnd end, uint instance)
    {
        yield return new WaitForSeconds(NativeEndSeconds);
        if (_fight.Here?.Instance != instance) yield break;
        if (!_isSceneHost()) yield break;
        PlayMakerFSM machine = EndMachine(end);
        if (machine != null && !Unstarted(machine)) yield break;
        if (machine == null)
        {
            _log.Warn($"Fight {_fight.State.FightId}: bosses defeated, but {end.Object} / {end.Fsm} is not in the room.");
            _fight.ReportEnd();
            yield break;
        }

        _log.Info($"Fight {_fight.State.FightId}: bosses defeated with {end.Fsm} in {machine.ActiveStateName}; moving it to {end.State}.");
        machine.SetState(end.State);
    }

    // A player who does not host the room holds the encounter FSM at its start, so its end state, which frees
    // the camera and the arena's local pieces, is only reached once the server has the victory.
    private void FollowVictory(Sincroniza.Protocol.FightStatePacket state)
    {
        try
        {
            BossFight fight = _fight.Describe(state);
            if (fight?.End?.Kind != FightEndKind.FsmState || _isSceneHost()) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != state.Scene) return;
            PlayMakerFSM machine = EndMachine(fight.End);
            if (machine == null || machine.ActiveStateName == fight.End.State) return;
            _log.Info($"Fight {state.FightId}: victory announced with {fight.End.Fsm} in {machine.ActiveStateName}; moving it to {fight.End.State}.");
            machine.SetState(fight.End.State);
        }
        catch (Exception e)
        {
            _log.Error($"Fight victory observation failed: {e}");
        }
    }

    private static PlayMakerFSM EndMachine(FightEnd end) => UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>()
        .FirstOrDefault(candidate => Matches(candidate.gameObject.name, end.Object) && candidate.FsmName == end.Fsm);

    private bool Unstarted(PlayMakerFSM machine)
    {
        string state = machine.ActiveStateName;
        return FsmHold.IsWaitState(state) || (_fight.Description?.Starts.Any(start => start.Fsm == machine.FsmName && start.FromState == state) ?? false);
    }

    // HKMP's active client entity is instantiated from the room's original object.
    private static bool Matches(string actual, string expected) => actual == expected || actual == expected + "(Clone)";
}
