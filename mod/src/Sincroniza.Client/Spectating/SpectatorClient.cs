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

namespace Sincroniza.Client.Spectating {
    public sealed class SpectatorClient : MonoBehaviour {
        // Beyond this distance the camera would sweep across the room, so the switch uses a white veil instead.
        private const float SlideDistance = 15f;
        private const float ExitFadeLimit = 1f;

        private readonly SpectatorSession _session = new SpectatorSession();
        private readonly WatchedPlayer _watched = new WatchedPlayer();
        private readonly SpectatorCamera _camera = new SpectatorCamera();
        private readonly SpectatorBody _body = new SpectatorBody();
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
        private bool _revealed;

        public SpectatorPhase Phase => _session.Phase;
        public ushort? WatchedPlayerId => _watched.Current;
        public bool CameraReady => _revealed;
        public Sincroniza.Protocol.FightStatePacket Fight => _fight.State;
        private bool HoldingBody => Phase == SpectatorPhase.Returning || Phase == SpectatorPhase.Watching
            || (Phase == SpectatorPhase.Leaving && !_leaving);
        private bool HoldFade => !_revealed && !_leaving && Phase != SpectatorPhase.None;

        public static SpectatorClient Attach(IClientManager manager, CombatPlayers combat, FightClient fight, Localizer texts, ILog log) {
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

        private void Register() {
            if (!SpectatorEntry.Available) {
                // Players still die and respawn as in the game; only the return to the arena is unavailable.
                // Remote spectators are still hidden, because the phase here never leaves None.
                _log.Error("Spectator mode disabled: HeroController.FinishedEnteringScene was not found.");
                return;
            }

            new SpectatorEntry(() => HoldingBody && _entering).Register();
            new SpectatorFade(() => HoldFade).Register();
            ModHooks.BeforePlayerDeadHook += Dying;
            On.GameManager.ReadyForRespawn += RespawnReady;
            On.HeroController.FinishedEnteringScene += Entered;
            // HKMP creates replacement lock areas after sceneLoaded; their Awake keeps the scene cache current.
            On.CameraLockArea.Awake += (original, area) => { original(area); _camera.Track(area); };
            _fight.Changed += state => { if (!state.Active) _session.End(state.FightId, state.Instance); };
            _manager.DisconnectEvent += () => _session.Disconnect();
            UnitySceneManager.sceneLoaded += (scene, _) => {
                _camera.Loaded(scene);
                if (HoldingBody) _body.Apply();
            };
            UnitySceneManager.sceneUnloaded += _camera.Unloaded;
        }

        private void Dying() {
            var game = GameManager.instance;
            var scene = UnitySceneManager.GetActiveScene().name;
            if (game == null || !_fight.ActiveIn(scene) || PlayerData.instance.permadeathMode != 0) return;
            // Ordinary encounters use the barrier but preserve native death and bench respawn.
            if (_fight.Description?.Bosses.Count == 0) return;
            if (!_session.Die(_fight.State.FightId, _fight.State.Instance)) return;
            _arena = scene;
            _gate = game.entryGateName;
            _log.Info($"Fight {_session.FightId}: preserving native death before spectator return.");
        }

        private void RespawnReady(On.GameManager.orig_ReadyForRespawn original, GameManager game, bool firstLevel) {
            if (Phase != SpectatorPhase.Dying) { original(game, firstLevel); return; }
            // Arriving in an empty arena would make the spectator HKMP's scene host and rebuild the boss from scratch.
            if (!LivingPlayers().Any()) {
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
            game.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = _arena, EntryGateName = _gate, PreventCameraFadeOut = true,
                WaitForSceneTransitionCameraFade = false, AlwaysUnloadUnusedAssets = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
            _log.Info($"Fight {_session.FightId}: returning to {_arena} as spectator.");
        }

        private void Entered(On.HeroController.orig_FinishedEnteringScene original, HeroController hero,
            bool hazardMarker, bool preventRunBob) {
            original(hero, HoldingBody ? false : hazardMarker, preventRunBob);
            _entering = false;
            if (_leaving) { Reset(); return; }
            if (!HoldingBody) return;
            _body.Apply();
            _session.Arrived();
            _log.Info($"Spectator arrival: {Phase}, scene {UnitySceneManager.GetActiveScene().name}.");
        }

        private void Update() {
            if (Phase == SpectatorPhase.Leaving && !_entering && !_leaving) StartCoroutine(Leave());
            if (Phase != SpectatorPhase.Watching) return;
            var before = _watched.Current;
            _watched.Update(LivingPlayers());
            if (_revealed && _watched.Current.HasValue && _watched.Current != before) Switched(before, 1);
            var input = InputHandler.Instance;
            if (input != null && input.inputActions.left.WasPressed) Move(-1);
            if (input != null && input.inputActions.right.WasPressed) Move(1);
            if (!_revealed && !_positioning && _watched.Current.HasValue) StartCoroutine(Reveal());
        }

        public void Move(int direction) {
            if (Phase != SpectatorPhase.Watching || !_revealed) return;
            var before = _watched.Current;
            _watched.Move(direction);
            if (_watched.Current != before) Switched(before, direction);
        }

        private void Switched(ushort? before, int direction) {
            var next = _manager.GetPlayer(_watched.Current.Value);
            var previous = before.HasValue ? _manager.GetPlayer(before.Value) : null;
            var far = previous?.PlayerObject == null || next?.PlayerObject == null
                || Vector2.Distance(previous.PlayerObject.transform.position, next.PlayerObject.transform.position) > SlideDistance;
            _presentation.Switch(next?.Username ?? string.Empty, direction, far);
        }

        private IEnumerable<ushort> LivingPlayers() {
            foreach (var player in _manager.Players) {
                if (_combat.StatusOf(player.Id) == CombatStatus.Alive && player.IsInLocalScene
                    && player.PlayerObject != null && player.PlayerObject.activeInHierarchy) yield return player.Id;
            }
        }

        private void Follow() {
            if (!_watched.Current.HasValue) return;
            var player = _manager.GetPlayer(_watched.Current.Value);
            if (player?.PlayerObject != null) _camera.Follow(player.PlayerObject.transform.position);
        }

        // After Update, so the camera uses the position the watched player has in this frame.
        private void LateUpdate() {
            _visibility.Apply();
            if (!HoldingBody) return;
            _body.Keep();
            if (_revealed) _presentation.Keep();
            if (Phase == SpectatorPhase.Watching) Follow();
        }

        private IEnumerator Reveal() {
            _positioning = true;
            var target = _watched.Current;
            var camera = GameManager.instance.cameraCtrl;
            _camera.Reset();
            camera.SetMode(CameraController.CameraMode.FOLLOWING);
            camera.camTarget.mode = CameraTarget.TargetMode.FOLLOW_HERO;
            Follow();
            // The native positioning routine waits for physics and applies the room's camera bounds.
            yield return camera.StartCoroutine("DoPositionToHero", false);
            _positioning = false;
            if (Phase != SpectatorPhase.Watching || !target.HasValue || _watched.Current != target) yield break;
            _revealed = true;
            camera.FadeSceneIn();
            _presentation.Enter(_manager.GetPlayer(target.Value)?.Username ?? string.Empty);
            _log.Info("Spectator camera positioned; revealing the fight.");
        }

        private IEnumerator Leave() {
            _leaving = true;
            // The dream border dissolves first, then the screen darkens as in the game's death.
            _presentation.Exit();
            for (var waited = 0f; !_presentation.Gone && waited < ExitFadeLimit; waited += Time.unscaledDeltaTime) yield return null;
            _camera.Reset();
            GameManager.instance.cameraCtrl.FadeOut(CameraFadeType.LEVEL_TRANSITION);
            yield return new WaitForSeconds(0.5f);
            _log.Info("Spectator leaving for the native bench respawn.");
            HeroController.instance.RegainControl();
            HeroController.instance.StartAnimationControl();
            GameManager.instance.ReadyForRespawn(false);
        }

        private void Reset() {
            _presentation.Restore();
            _combat.Spectating = false;
            _session.Reset();
            _watched.Reset();
            _camera.Reset();
            _entering = false;
            _leaving = false;
            _positioning = false;
            _revealed = false;
        }
    }
}
