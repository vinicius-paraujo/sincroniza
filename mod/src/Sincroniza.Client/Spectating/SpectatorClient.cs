using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using Hkmp.Api.Client;
using Modding;
using Sincroniza.Client.Bosses;
using Sincroniza.Client.Session;
using Sincroniza.Client.Spectating.Presentation;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Core.Spectating;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Spectating
{
    public sealed class SpectatorClient : MonoBehaviour
    {
        // Beyond this distance the camera would sweep across the room, so the switch uses a white veil instead.
        private const float SlideDistance = 15f;
        private const float ExitFadeLimit = 1f;

        private readonly SpectatorSession _session = new SpectatorSession();
        private readonly WatchedPlayer _watched = new WatchedPlayer();
        private readonly SpectatorCamera _camera = new SpectatorCamera();
        private readonly SpectatorBody _body = new SpectatorBody();
        private readonly SpectatorShades _shades = new SpectatorShades();
        private IClientManager _manager;
        private CombatPlayers _combat;
        private FightClient _fight;
        private ILog _log;
        private SpectatorVisibility _visibility;
        private SpectatorPresentation _presentation;
        private string _arena;
        private string _gate;
        private bool _entering;
        private bool _leaving;
        private bool _positioning;
        private Coroutine _revealRoutine;
        private Coroutine _cameraRoutine;
        private bool _revealed;
        private bool _voluntary;
        private string _returnScene, _returnGate;

        public SpectatorPhase Phase => _session.Phase;
        public ushort? WatchedPlayerId => _watched.Current;
        public bool CameraReady => _revealed;
        public Sincroniza.Protocol.FightStatePacket Fight => _fight.State;
        private bool HoldingBody => Phase == SpectatorPhase.Returning || Phase == SpectatorPhase.Watching
            || (Phase == SpectatorPhase.Leaving && !_leaving);
        private bool HoldFade => !_revealed && !_leaving && Phase != SpectatorPhase.None;

        public static SpectatorClient Attach(IClientManager manager, CombatPlayers combat, FightClient fight, Localizer texts, ILog log)
        {
            var host = new GameObject("Sincroniza Spectator");
            DontDestroyOnLoad(host);
            var client = host.AddComponent<SpectatorClient>();
            client._manager = manager;
            client._combat = combat;
            client._fight = fight;
            client._log = log;
            client._visibility = new SpectatorVisibility(manager, combat);
            client._presentation = new SpectatorPresentation(manager, texts);
            client.Register();
            return client;
        }

        private void Register()
        {
            if (!SpectatorEntry.Available)
            {
                // Players still die and respawn as in the game; only the return to the arena is unavailable.
                // Remote spectators are still hidden, because the phase here never leaves None.
                _log.Error("Spectator mode disabled: HeroController.FinishedEnteringScene was not found.");
                return;
            }

            new SpectatorEntry(() => HoldingBody && _entering, gate => BeginVoluntary(gate, true)).Register();
            new SpectatorFade(() => HoldFade).Register();
            ModHooks.BeforePlayerDeadHook += Dying;
            On.GameManager.ReadyForRespawn += RespawnReady;
            On.HeroController.FinishedEnteringScene += Entered;
            // HKMP creates replacement lock areas after sceneLoaded; their Awake keeps the scene cache current.
            On.CameraLockArea.Awake += (original, area) => { original(area); _camera.Track(area); };
            _fight.RosterChanged += () =>
            {
                if (!_fight.Roster.Active) _session.End(_session.FightId, _session.Instance);
                else if (HeroController.instance != null && !HeroController.instance.cState.transitioning)
                    BeginVoluntary(Object.FindObjectsOfType<TransitionPoint>(true)
                        .FirstOrDefault(gate => gate.name == GameManager.instance.entryGateName));
            };
            _fight.Changed += state =>
            {
                if (!state.Active) { _shades.Restore(); _session.End(state.FightId, state.Instance); }
            };
            _manager.DisconnectEvent += () => { _shades.Restore(); _session.Disconnect(); };
            UnitySceneManager.sceneLoaded += (scene, _) =>
            {
                _camera.Loaded(scene);
                if (HoldingBody) _body.Apply();
            };
            UnitySceneManager.sceneUnloaded += scene =>
            {
                if (Phase == SpectatorPhase.None && HeroController.instance != null
                    && !HeroController.instance.cState.dead && PlayerData.instance.health > 0)
                    _fight.Roster.LeaveLocally(scene.name);
                _shades.Restore(); _camera.Unloaded(scene);
            };
        }

        private void BeginVoluntary(TransitionPoint gate, bool entering = false)
        {
            var hero = HeroController.instance;
            var scene = UnitySceneManager.GetActiveScene().name;
            var roster = _fight.Roster;
            if (Phase != SpectatorPhase.None || hero == null || hero.cState.dead || PlayerData.instance.health <= 0
                || !roster.InScene(scene) || roster.LocalCanFight(scene)) return;
            if (gate == null || string.IsNullOrEmpty(gate.targetScene))
            {
                _log.Warn($"Spectator return has no entrance in {scene}; waiting for native entry.");
                return;
            }
            if (!_session.Observe(roster.FightId, roster.Instance)) return;
            _voluntary = true;
            _arena = scene; _gate = gate.name;
            _returnScene = gate.targetScene; _returnGate = gate.entryPoint;
            _combat.Spectating = true;
            _entering = entering || hero.cState.transitioning;
            _revealed = false;
            _body.Apply();
            if (!_entering) _session.Arrived();
            _log.Info($"Fight {roster.FightId} instance {roster.Instance}: reentered as a voluntary spectator.");
        }

        private void Dying()
        {
            var game = GameManager.instance;
            var scene = UnitySceneManager.GetActiveScene().name;
            _log.Info($"Native death in {scene}: spectator {Phase}, fight {_fight.State?.FightId}, active {_fight.State?.Active}, fight scene {_fight.State?.Scene}.");
            if (game == null || !_fight.ActiveIn(scene) || PlayerData.instance.permadeathMode != 0) return;
            if (!_session.Die(_fight.State.FightId, _fight.State.Instance)) return;
            _arena = scene;
            _gate = game.entryGateName;
            _log.Info($"Fight {_session.FightId}: preserving native death before spectator return.");
        }

        private void RespawnReady(On.GameManager.orig_ReadyForRespawn original, GameManager game, bool firstLevel)
        {
            if (Phase != SpectatorPhase.Dying)
            {
                // Native bench respawn owns the next scene; no spectator fade or coroutine may survive it.
                if (Phase != SpectatorPhase.None) Reset();
                original(game, firstLevel);
                return;
            }
            // Arriving in an empty arena would make the spectator HKMP's scene host and rebuild the boss from scratch.
            if (!LivingPlayers(requireBody: false).Any())
            {
                _log.Info($"Fight {_session.FightId}: no living player in {_arena}; respawning at the bench.");
                Reset();
                original(game, firstLevel);
                return;
            }

            if (!_session.RespawnReady()) { Reset(); original(game, firstLevel); return; }

            _combat.Spectating = true;
            _entering = true;
            _revealed = false;
            // An arena has no bench spawn point. Enter through its gate after the native death has saved.
            game.RespawningHero = false;
            HeroController.instance.ResetState();
            _body.Apply();
            game.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = _arena,
                EntryGateName = _gate,
                PreventCameraFadeOut = true,
                WaitForSceneTransitionCameraFade = false,
                AlwaysUnloadUnusedAssets = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
            _log.Info($"Fight {_session.FightId}: returning to {_arena} as spectator.");
        }

        private void Entered(On.HeroController.orig_FinishedEnteringScene original, HeroController hero,
            bool hazardMarker, bool preventRunBob)
        {
            original(hero, HoldingBody ? false : hazardMarker, preventRunBob);
            _entering = false;
            if (_leaving) { Reset(); return; }
            if (!HoldingBody) return;
            _body.Apply();
            _session.Arrived();
            _log.Info($"Spectator arrival: {Phase}, scene {UnitySceneManager.GetActiveScene().name}.");
        }

        private void Update()
        {
            if (_session.DeathStalled(Time.unscaledDeltaTime))
            {
                _log.Warn("Spectator death never reached its respawn; returning control of the screen to the game.");
                Reset();
            }
            if (_session.EntryStalled(_entering, Time.unscaledDeltaTime))
            {
                _log.Warn($"Spectator entry to {_arena} did not finish; leaving for the bench.");
                _entering = false;
            }
            if (Phase == SpectatorPhase.Leaving && !_entering && !_leaving) StartCoroutine(Leave());
            if (Phase != SpectatorPhase.Watching) return;
            var before = _watched.Current;
            _watched.Update(LivingPlayers());
            _session.Tick(_watched.Current.HasValue, _revealed, Time.unscaledDeltaTime);
            if (Phase == SpectatorPhase.Leaving)
            {
                _log.Warn("Spectator target or camera unavailable for ten seconds; returning to the bench.");
                return;
            }
            if (_revealed && _watched.Current.HasValue && _watched.Current != before) Switched(before, 1);
            var input = InputHandler.Instance;
            if (input != null && input.inputActions.left.WasPressed) Move(-1);
            if (input != null && input.inputActions.right.WasPressed) Move(1);
            if (!_revealed && !_positioning && _watched.Current.HasValue) _revealRoutine = StartCoroutine(Reveal());
        }

        public void Move(int direction)
        {
            if (Phase != SpectatorPhase.Watching || !_revealed) return;
            var before = _watched.Current;
            _watched.Move(direction);
            if (_watched.Current != before) Switched(before, direction);
        }

        private void Switched(ushort? before, int direction)
        {
            var next = _manager.GetPlayer(_watched.Current.Value);
            var previous = before.HasValue ? _manager.GetPlayer(before.Value) : null;
            var far = previous?.PlayerObject == null || next?.PlayerObject == null
                || Vector2.Distance(previous.PlayerObject.transform.position, next.PlayerObject.transform.position) > SlideDistance;
            _presentation.Switch(next?.Username ?? string.Empty, direction, far);
        }

        private IEnumerable<ushort> LivingPlayers(bool requireBody = true)
        {
            foreach (var player in _manager.Players)
            {
                if (_combat.StatusOf(player.Id) == CombatStatus.Alive && player.IsInLocalScene
                    // Body creation can lag behind presence during a scene-host handover.
                    && (!requireBody || (player.PlayerObject != null && player.PlayerObject.activeInHierarchy))) yield return player.Id;
            }
        }

        private void Follow()
        {
            if (!_watched.Current.HasValue) return;
            var player = _manager.GetPlayer(_watched.Current.Value);
            if (player?.PlayerObject != null) _camera.Follow(player.PlayerObject.transform.position);
        }

        // After Update, so the camera uses the position the watched player has in this frame.
        private void LateUpdate()
        {
            _visibility.Apply();
            var hideShades = SpectatorShades.ShouldHide(
                _fight.ActiveIn(UnitySceneManager.GetActiveScene().name),
                Phase, _manager.Players.Any(player => player.IsInLocalScene
                    && (_combat.StatusOf(player.Id) == CombatStatus.Dead
                        || _combat.StatusOf(player.Id) == CombatStatus.Spectating)));
            _shades.Apply(hideShades
                ? Object.FindObjectsOfType<HealthManager>().Where(health => SpectatorShades.IsShade(health.name)).Select(health => health.gameObject)
                : Enumerable.Empty<GameObject>(), hideShades);
            if (!HoldingBody) return;
            _body.Keep();
            if (_revealed) _presentation.Keep();
            if (Phase == SpectatorPhase.Watching) Follow();
        }

        private IEnumerator Reveal()
        {
            _positioning = true;
            var target = _watched.Current;
            var camera = GameManager.instance.cameraCtrl;
            _camera.Reset();
            camera.SetMode(CameraController.CameraMode.FOLLOWING);
            camera.camTarget.mode = CameraTarget.TargetMode.FOLLOW_HERO;
            Follow();
            // The native positioning routine waits for physics and applies the room's camera bounds.
            _cameraRoutine = camera.StartCoroutine("DoPositionToHero", false);
            yield return _cameraRoutine;
            _cameraRoutine = null;
            _positioning = false;
            if (Phase != SpectatorPhase.Watching || !target.HasValue || _watched.Current != target) yield break;
            _revealed = true;
            camera.FadeSceneIn();
            _presentation.Enter(_manager.GetPlayer(target.Value)?.Username ?? string.Empty);
            _log.Info("Spectator camera positioned; revealing the fight.");
        }

        private IEnumerator Leave()
        {
            _leaving = true;
            CancelReveal();
            // The dream border dissolves first, then the screen darkens as in the game's death.
            _presentation.Exit();
            for (var waited = 0f; !_presentation.Gone && waited < ExitFadeLimit; waited += Time.unscaledDeltaTime) yield return null;
            _camera.Reset();
            if (_voluntary)
            {
                var scene = _returnScene; var gate = _returnGate;
                _body.RestoreLiving();
                Reset();
                GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
                {
                    SceneName = scene,
                    EntryGateName = gate,
                    EntryDelay = 0f,
                    Visualization = GameManager.SceneLoadVisualizations.Default,
                    AlwaysUnloadUnusedAssets = false,
                });
                _log.Info($"Voluntary spectator returning to {scene} without death or resource changes.");
                yield break;
            }
            // Bench respawn emits RESPAWN, which only the death fade's waiting state consumes.
            GameManager.instance.cameraCtrl.FadeOut(CameraFadeType.HERO_DEATH);
            yield return new WaitForSeconds(0.8f);
            _log.Info("Spectator leaving for the native bench respawn.");
            HeroController.instance.RegainControl();
            HeroController.instance.StartAnimationControl();
            GameManager.instance.ReadyForRespawn(false);
        }

        private void CancelReveal()
        {
            if (_revealRoutine != null) StopCoroutine(_revealRoutine);
            if (_cameraRoutine != null && GameManager.instance?.cameraCtrl != null)
                GameManager.instance.cameraCtrl.StopCoroutine(_cameraRoutine);
            _revealRoutine = null;
            _cameraRoutine = null;
            _positioning = false;
        }

        private void OnDisable() => _shades.Restore();
        private void OnDestroy() => _shades.Restore();

        private void Reset()
        {
            _shades.Restore();
            CancelReveal();
            _presentation.Restore();
            _combat.Spectating = false;
            _session.Reset();
            _watched.Reset();
            _camera.Reset();
            _entering = false;
            _leaving = false;
            _positioning = false;
            _revealed = false;
            _voluntary = false;
            _returnScene = _returnGate = null;
        }
    }
}
