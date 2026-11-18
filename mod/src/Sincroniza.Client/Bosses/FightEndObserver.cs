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

namespace Sincroniza.Client.Bosses
{
    public sealed class FightEndObserver
    {
        private const float NativeEndSeconds = 1.5f;
        private readonly FightClient _fight;
        private readonly ILog _log;
        private readonly Func<bool> _isSceneHost;
        private readonly HashSet<string> _defeated = new HashSet<string>();
        private uint _instance;
        private Hook _stateHook;

        public FightEndObserver(FightClient fight, Func<bool> isSceneHost, ILog log)
        {
            _fight = fight; _isSceneHost = isSceneHost; _log = log;
        }

        public void Register()
        {
            // Every death is announced too; only a new fight forgets the bosses already defeated.
            _fight.Changed += state =>
            {
                if (state.Victory) FollowVictory(state);
                if (state.Instance == _instance) return;
                _instance = state.Instance;
                _defeated.Clear();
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
            On.HealthManager.Die += EnemyDied;
        }

        private void EnterState(Action<FsmState> original, FsmState state)
        {
            try
            {
                var end = _fight.State?.Active == true ? _fight.Description?.End : null;
                if (end != null && end.Kind == FightEndKind.FsmState && state.Fsm.Owner != null
                    && _fight.ActiveIn(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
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

        private void EnemyDied(On.HealthManager.orig_Die original, HealthManager enemy, float? direction,
            AttackTypes attackType, bool ignoreEvasion)
        {
            var name = enemy.gameObject.name;
            var scene = enemy.gameObject.scene.name;
            original(enemy, direction, attackType, ignoreEvasion);
            try
            {
                // HKMP can reject a client-side Die call. Only an actual native death may end the fight.
                if (!enemy.isDead) return;
                var fight = _fight.Description;
                if (fight?.End == null || _fight.State?.Active != true || !fight.Scenes.Contains(scene)) return;
                var boss = fight.Bosses.FirstOrDefault(expected => Matches(name, expected));
                if (boss == null) return;
                _defeated.Add(boss);
                if (_defeated.Count != fight.Bosses.Count) return;
                if (fight.End.Kind == FightEndKind.BossesDefeated) _fight.ReportEnd();
                else GameManager.instance.StartCoroutine(FinishEncounter(fight.End, _fight.State.Instance));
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
            if (_fight.State?.Active != true || _fight.State.Instance != instance) yield break;
            if (!_isSceneHost()) yield break;
            var machine = EndMachine(end);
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
                var fight = _fight.Description;
                if (fight?.End?.Kind != FightEndKind.FsmState || state.FightId != fight.Id || _isSceneHost()) return;
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != state.Scene) return;
                var machine = EndMachine(fight.End);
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
            var state = machine.ActiveStateName;
            return FsmHold.IsWaitState(state) || (_fight.Description?.Starts.Any(start => start.Fsm == machine.FsmName && start.FromState == state) ?? false);
        }

        // HKMP's active client entity is instantiated from the room's original object.
        private static bool Matches(string actual, string expected) => actual == expected || actual == expected + "(Clone)";
    }
}
