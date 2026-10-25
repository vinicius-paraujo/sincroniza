using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Finds the start of each known fight in a loaded scene and holds it.
    /// </summary>
    public sealed class FightStarts {
        private readonly BossCatalog _catalog;
        private readonly ILog _log;
        private readonly List<HeldStart> _held = new List<HeldStart>();
        private readonly HashSet<Fsm> _prepared = new HashSet<Fsm>();
        private Hook _enterHook;
        private Hook _eventHook;
        private Action<string, bool> _reached;

        public FightStarts(BossCatalog catalog, ILog log) {
            _catalog = catalog;
            _log = log;
        }

        public IEnumerable<HeldStart> Held => _held;

        public IEnumerable<HeldStart> Of(string fightId) => _held.Where(h => h.FightId == fightId);

        public IEnumerable<BossFight> InScene(string scene) => _catalog.InScene(scene);

        public BossFight Fight(string id) => _catalog.All.FirstOrDefault(fight => fight.Id == id);

        public void ActivateHitStart(string fightId) {
            var fight = Fight(fightId);
            if (fight?.RequiresHit != true) return;
            foreach (var start in Of(fightId).ToArray()) {
                // Only the native body wakes. Arena controllers follow its own events after release.
                if (fight.Bosses.Any(name => start.MatchesObject(name)) && start.NativeRunning && start.AtSource)
                    start.Machine.Event(FsmEvent.GetFsmEvent(start.Event));
            }
        }

        public bool IsHeldBoss(HealthManager health) => _catalog.InScene(health.gameObject.scene.name)
            .Any(fight => fight.Bosses.Any(name => health.gameObject.name == name || health.gameObject.name == name + "(Clone)")
                && Of(fight.Id).Any(start => start.Hold.IsHeld));

        public void Register(Action<string, bool> reached) {
            _reached = reached;
            // Scene loading alone misses newly instantiated HKMP FSM templates. Prepare before native actions run.
            _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>) OnEnter);
            // PlayMaker checks global transitions before local transitions. A stun must not escape the wait.
            _eventHook = new Hook(typeof(Fsm).GetMethod(nameof(Fsm.ProcessEvent)),
                (Action<Action<Fsm, FsmEvent, FsmEventData>, Fsm, FsmEvent, FsmEventData>) OnEvent);
        }

        private void OnEvent(Action<Fsm, FsmEvent, FsmEventData> original, Fsm fsm, FsmEvent evt, FsmEventData data) {
            if (!FsmHold.IsControlEvent(evt) && _held.Any(start => start.Machine == fsm && start.Hold.IsHeld)) return;
            original(fsm, evt, data);
        }

        private void OnEnter(Action<FsmState> original, FsmState state) {
            if (state.Fsm.Owner is PlayMakerFSM owner) Prepare(owner);
            original(state);
        }

        private void Prepare(PlayMakerFSM fsm) {
            if (!_prepared.Add(fsm.Fsm)) return;
            foreach (var fight in _catalog.InScene(fsm.gameObject.scene.name)) {
                foreach (var start in fight.Starts.Where(start => Matches(fsm, start.Object, start.Fsm))) {
                    Install(fsm, fight.Id, start, _reached);
                }
            }
        }

        /// <summary>Holds the starts that live in a scene that was just loaded.</summary>
        /// <param name="reached">Called with the fight id when the game tries to begin that fight.</param>
        public void InstallIn(Scene scene, Action<string, bool> reached) {
            foreach (var fight in _catalog.InScene(scene.name)) {
                foreach (var start in fight.Starts) {
                    foreach (var fsm in FindFsms(scene, start.Object, start.Fsm)) {
                        Install(fsm, fight.Id, start, reached);
                        _prepared.Add(fsm.Fsm);
                    }
                }
            }
        }

        private void Install(PlayMakerFSM fsm, string fightId, FightStart start, Action<string, bool> reached) {
            if (_held.Any(entry => entry.Machine == fsm.Fsm && entry.FromState == start.FromState && entry.Event == start.Event)) return;
            try {
                if (!fsm.Fsm.Preprocessed) fsm.Preprocess();
                var hold = FsmHold.Install(fsm, start.FromState, start.Event, () => reached(fightId, start.CountsArrival), start.RearmState);
                if (hold == null) {
                    _log.Warn($"Fight {fightId}: {start.Object} / {start.Fsm} has no {start.Event} from {start.FromState}.");
                    return;
                }
                _held.Add(new HeldStart(fightId, hold, fsm, start));
                _log.Info($"Fight {fightId}: holding {start.Event} from {start.FromState} on {fsm.name}.");
            } catch (Exception error) {
                // A changed or unavailable encounter must not prevent installing the other starts in this room.
                _log.Error($"Fight {fightId}: could not hold {start.Object} / {start.Fsm}: {error}");
            }
        }

        public void RemoveScene(Scene scene) {
            _held.RemoveAll(start => start.Scene == scene);
            _prepared.RemoveWhere(fsm => fsm.Owner == null || fsm.GameObject.scene == scene);
        }

        private static bool Matches(PlayMakerFSM fsm, string obj, string machine) =>
            (fsm.gameObject.name == obj || fsm.gameObject.name == obj + "(Clone)") && fsm.FsmName == machine;

        private static IEnumerable<PlayMakerFSM> FindFsms(Scene scene, string objectName, string fsmName) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                .Where(fsm => Matches(fsm, objectName, fsmName));
    }

    /// <summary>
    /// A held start and the object whose area marks it.
    /// </summary>
    public sealed class HeldStart {
        // How far the knight must move from a start without its own area before it counts as away.
        private const float AwayDistance = 4f;

        private readonly GameObject _marker;

        public HeldStart(string fightId, FsmHold hold, PlayMakerFSM fsm, FightStart start) {
            FightId = fightId;
            Hold = hold;
            _marker = fsm.gameObject;
            Scene = _marker.scene;
            Machine = fsm.Fsm;
            FromState = start.FromState;
            Event = start.Event;
            CountsArrival = start.CountsArrival;
        }

        public string FightId { get; }
        public FsmHold Hold { get; }
        public Scene Scene { get; }
        public Fsm Machine { get; }
        public string FromState { get; }
        public string Event { get; }
        public bool CountsArrival { get; }

        public bool NativeRunning => _marker != null && _marker.activeInHierarchy
            && Machine.Owner is PlayMakerFSM owner && owner.enabled;

        public bool AtSource => _marker != null && Machine.ActiveStateName == FromState;

        public bool MatchesObject(string name) => _marker != null
            && (_marker.name == name || _marker.name == name + "(Clone)");

        public bool IsAway(Vector2 knight) {
            if (_marker == null) {
                return true;
            }

            var area = _marker.GetComponent<Collider2D>();
            return area != null
                ? !area.OverlapPoint(knight)
                : Vector2.Distance(knight, _marker.transform.position) > AwayDistance;
        }
    }
}
