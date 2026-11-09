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

        /// <summary>
        /// Begins the native fight when none of its starts was reached. Knights that wait in an arena's area may
        /// never touch its trigger, which then stays in its first state: released, the fight would only begin once
        /// someone walked into it, and the room would stand still meanwhile. The arena's start, not the boss's
        /// own, is sent its event as the trigger would, and goes on at once instead of counting as an arrival; a boss
        /// woken by its own area, which the arena only follows, is sent its event instead.
        /// </summary>
        public void Begin(string fightId) {
            var fight = Fight(fightId);
            if (fight == null || !(fight.AreaArrival || fight.WaitGate != null)) return;
            var starts = Of(fightId).ToArray();
            if (starts.Any(start => start.Hold.IsHeld)) return;
            var ready = starts.Where(start => start.CountsArrival && start.NativeRunning && start.AtSource).ToArray();
            var chosen = ready.FirstOrDefault(start => start.Sensor != null)
                ?? ready.FirstOrDefault(start => !fight.Bosses.Any(name => start.MatchesObject(name)));
            if (chosen == null) return;
            _beginning = true;
            try {
                chosen.Machine.Event(FsmEvent.GetFsmEvent(chosen.Event));
            } finally {
                _beginning = false;
            }
            chosen.Hold.Release();
            _log.Info($"Fight {fightId}: no start was reached; began it from {chosen.FromState} with {chosen.Event}.");
        }

        private bool _beginning;

        /// <summary>
        /// Whether the game reaching a start counts as this player arriving. A start woken by an area is also
        /// woken by another player's body standing in it, which is not this player's arrival.
        /// </summary>
        public Func<HeldStart, bool> Counts { get; set; }

        public bool IsHeldBoss(HealthManager health) => _catalog.InScene(health.gameObject.scene.name)
            .Any(fight => fight.Bosses.Concat(fight.ArenaEnemies).Any(name => health.gameObject.name == name || health.gameObject.name == name + "(Clone)")
                && Of(fight.Id).Any(start => start.Hold.IsHeld)) || IsHeldArenaEnemy(health);

        // An arena counts its enemies down as they die, and some of them already stand in the room before the
        // battle begins. One killed while the start is held is subtracted before its wave is counted, the count
        // never reaches zero and the waves stop for good; until the start is released they cannot be hurt.
        private static readonly System.Reflection.FieldInfo BattleSceneField = typeof(HealthManager).GetField("battleScene",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        private bool IsHeldArenaEnemy(HealthManager health) {
            var arena = BattleSceneField?.GetValue(health) as UnityEngine.GameObject;
            return arena != null && _held.Any(start => start.Hold.IsHeld && start.Machine.GameObject == arena);
        }

        public void Register(Action<string, bool> reached) {
            _reached = reached;
            // Scene loading alone misses newly instantiated HKMP FSM templates. Prepare before native actions run.
            _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>) OnEnter);
            // PlayMaker checks global transitions before local transitions. A stun must not escape the wait.
            _eventHook = new Hook(typeof(Fsm).GetMethod(nameof(Fsm.ProcessEvent)),
                (Action<Action<Fsm, FsmEvent, FsmEventData>, Fsm, FsmEvent, FsmEventData>) OnEvent);
        }

        /// <summary>Called with the fight id when its encounter ended natively while its start was held.</summary>
        public Action<string> EndedEarly { get; set; }

        private void OnEvent(Action<Fsm, FsmEvent, FsmEventData> original, Fsm fsm, FsmEvent evt, FsmEventData data) {
            if (_locks.Count > 0 && evt != null && _locks.Any(entry => entry.Holds(fsm, evt.Name))) return;
            var held = _held.FirstOrDefault(start => start.Machine == fsm && start.Hold.IsHeld);
            if (held != null && !FsmHold.IsControlEvent(evt)) {
                if (!held.Hold.EndsEarly(evt)) return;
                original(fsm, evt, data);
                _log.Info($"Fight {held.FightId}: {evt.Name} ended the encounter while its start was held.");
                EndedEarly?.Invoke(held.FightId);
                return;
            }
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
            if (_catalog.InScene(scene.name).Any() && !_scenes.Contains(scene)) _scenes.Add(scene);
            foreach (var fight in _catalog.InScene(scene.name)) {
                LockIn(scene, fight);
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
                // A start begun by Sincroniza itself is not the game reporting that a player reached it.
                HeldStart entry = null;
                var hold = FsmHold.Install(fsm, start.FromState, start.Event, () => {
                    if (!_beginning && (Counts == null || entry == null || Counts(entry))) reached(fightId, start.CountsArrival);
                }, start.RearmState, start.EarlyEnd);
                if (hold == null) {
                    _log.Warn($"Fight {fightId}: {start.Object} / {start.Fsm} has no {start.Event} from {start.FromState}.");
                    return;
                }
                entry = new HeldStart(fightId, hold, fsm, start);
                _held.Add(entry);
                _log.Info($"Fight {fightId}: holding {start.Event} from {start.FromState} on {fsm.name}.");
            } catch (Exception error) {
                // A changed or unavailable encounter must not prevent installing the other starts in this room.
                _log.Error($"Fight {fightId}: could not hold {start.Object} / {start.Fsm}: {error}");
            }
        }

        private readonly List<RoomLock> _locks = new List<RoomLock>();

        /// <summary>Whether the server released a fight's start to everyone; set by the barrier.</summary>
        public Func<string, bool> Released { get; set; }

        // A fight has begun once the server released it, or, with nobody to wait for, once a start left its first
        // state on its own.
        private bool Begun(string fightId) => Released?.Invoke(fightId) == true
            || Of(fightId).Any(start => !start.Hold.IsHeld && start.NativeRunning && !start.AtSource);

        // Found when the lock is checked, not when the room loads: the end machine may live in the boss scene,
        // loaded after the room that holds the locked object. A guest's copy is moved to the end state when the
        // victory is announced, so the state is read on every player's game.
        private bool Ended(BossFight fight) {
            if (fight.End?.Kind != FightEndKind.FsmState) return false;
            var machine = FindAll(fight.End.Object, fight.End.Fsm).FirstOrDefault();
            return machine != null && machine.ActiveStateName == fight.End.State;
        }

        private void LockIn(Scene scene, BossFight fight) {
            foreach (var entry in fight.Locks) {
                var machines = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                    .Where(fsm => fsm.gameObject.name == entry.Object || fsm.gameObject.name == entry.Object + "(Clone)")
                    .Select(fsm => fsm.Fsm).ToList();
                if (machines.Count == 0) continue;
                Func<bool> open = entry.Until == LockUntil.Start ? (Func<bool>) (() => Begun(fight.Id)) : () => Ended(fight);
                foreach (var machine in machines) _locks.Add(new RoomLock(scene, machine, entry.Event, open));
                _log.Info($"Fight {fight.Id}: {entry.Object} ignores {entry.Event} until the fight's {entry.Until.ToString().ToLowerInvariant()}.");
            }
        }

        // The scenes of known fights that are loaded now, where an end machine may be looked for.
        private readonly List<Scene> _scenes = new List<Scene>();

        private IEnumerable<PlayMakerFSM> FindAll(string objectName, string fsmName) =>
            _scenes.SelectMany(scene => FindFsms(scene, objectName, fsmName));

        public void RemoveScene(Scene scene) {
            _locks.RemoveAll(entry => entry.Scene == scene);
            _scenes.Remove(scene);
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

    /// <summary>An object that ignores one event until a moment of its fight has come once.</summary>
    internal sealed class RoomLock {
        private readonly Fsm _locked;
        private readonly string _event;
        private readonly Func<bool> _opens;
        private bool _open;

        public RoomLock(Scene scene, Fsm locked, string evt, Func<bool> opens) {
            Scene = scene;
            _locked = locked;
            _event = evt;
            _opens = opens;
        }

        public Scene Scene { get; }

        // Once open the lock stays open, even if the fight moves on to another state afterwards. Only the one
        // event is dropped: the object's own setup events must still run, or a prize already taken would not
        // remove itself when the room loads.
        public bool Holds(Fsm fsm, string evt) {
            if (_open || fsm != _locked || evt != _event) return false;
            _open = _opens();
            return !_open;
        }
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
            Sensor = start.Sensor;
            if (Sensor != null) _area = new StartArea(Sensor, _marker.name);
        }

        public string FightId { get; }
        public FsmHold Hold { get; }
        public Scene Scene { get; }
        public Fsm Machine { get; }
        public string FromState { get; }
        public string Event { get; }
        public bool CountsArrival { get; }
        public string Sensor { get; }

        private readonly StartArea _area;

        /// <summary>Whether this player's own knight stands in the start's area.</summary>
        public bool Holds(Collider2D knight) => _area != null && _area.Holds(knight);

        public bool NativeRunning => _marker != null && _marker.activeInHierarchy
            && Machine.Owner is PlayMakerFSM owner && owner.enabled;

        public bool AtSource => _marker != null && Machine.ActiveStateName == FromState;

        /// <summary>
        /// Whether a knight standing in the start's area still sets it off: the machine waits at the start, or is held
        /// there; or the original is switched off because HKMP runs the boss on the scene host. A machine stopped
        /// on a live object, or one already past its start, begins nothing.
        /// </summary>
        public bool Armed => _marker != null && (!_marker.activeInHierarchy
            || (Machine.Owner is PlayMakerFSM owner && owner.enabled && (AtSource || Hold.IsHeld)));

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
