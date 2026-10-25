using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;

namespace Sincroniza.Client.Bosses {
    public sealed class FightEndObserver {
        private readonly FightClient _fight;
        private readonly ILog _log;
        private readonly HashSet<string> _defeated = new HashSet<string>();
        private uint _instance;
        private Hook _stateHook;

        public FightEndObserver(FightClient fight, ILog log) { _fight = fight; _log = log; }

        public void Register() {
            // Every death is announced too; only a new fight forgets the bosses already defeated.
            _fight.Changed += state => {
                if (state.Instance == _instance) return;
                _instance = state.Instance;
                _defeated.Clear();
            };
            try {
                // Observing entry preserves the game's actions and HKMP's action indexes, including transient end states.
                _stateHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                    (Action<Action<FsmState>, FsmState>) EnterState);
            } catch (Exception e) {
                _log.Error($"Fight end state observation unavailable: {e}");
            }
            On.HealthManager.Die += EnemyDied;
        }

        private void EnterState(Action<FsmState> original, FsmState state) {
            try {
                var end = _fight.State?.Active == true ? _fight.Description?.End : null;
                if (end != null && end.Kind == FightEndKind.FsmState && state.Fsm.Owner != null
                    && _fight.ActiveIn(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
                    && Matches(state.Fsm.GameObjectName, end.Object) && state.Fsm.Name == end.Fsm && state.Name == end.State) {
                    // The previous state tells a native victory from a jump caused by a restored or replayed state.
                    _log.Info($"Fight {_fight.State.FightId}: end state {end.Object} / {end.Fsm} / {end.State} entered from {state.Fsm.PreviousActiveState?.Name ?? "none"}.");
                    _fight.ReportEnd();
                }
            } catch (Exception e) {
                _log.Error($"Fight end observation failed: {e}");
            }
            original(state);
        }

        private void EnemyDied(On.HealthManager.orig_Die original, HealthManager enemy, float? direction,
            AttackTypes attackType, bool ignoreEvasion) {
            var name = enemy.gameObject.name;
            var scene = enemy.gameObject.scene.name;
            original(enemy, direction, attackType, ignoreEvasion);
            try {
                // HKMP can reject a client-side Die call. Only an actual native death may end the fight.
                if (!enemy.isDead) return;
                var fight = _fight.Description;
                if (fight?.End?.Kind != FightEndKind.BossesDefeated || _fight.State?.Active != true || !fight.Scenes.Contains(scene)) return;
                var boss = fight.Bosses.FirstOrDefault(expected => Matches(name, expected));
                if (boss == null) return;
                _defeated.Add(boss);
                if (_defeated.Count == fight.Bosses.Count) _fight.ReportEnd();
            } catch (Exception e) {
                _log.Error($"Boss defeat observation failed: {e}");
            }
        }

        // HKMP's active client entity is instantiated from the room's original object.
        private static bool Matches(string actual, string expected) => actual == expected || actual == expected + "(Clone)";
    }
}
