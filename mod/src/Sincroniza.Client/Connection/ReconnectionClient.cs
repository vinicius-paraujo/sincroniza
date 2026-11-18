using Hkmp.Api.Client;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using UnityEngine;

namespace Sincroniza.Client.Connection
{
    /// <summary>
    /// Keeps a client in the game when the server goes out of reach: pauses everything, shows the reconnection
    /// screen, reconnects on its own and lets the game go on once the server answers. The host's connection to
    /// its own server never travels through a tunnel, so the host never pauses.
    /// </summary>
    public sealed class ReconnectionClient : MonoBehaviour
    {
        private const float FadedAlpha = 0.3f;

        private readonly ReconnectionSession _session = new ReconnectionSession();
        private readonly GamePause _pause = new GamePause();
        private IClientManager _manager;
        private ReconnectionScreen _screen;
        private Localizer _texts;
        private ILog _log;
        private ReconnectionState _shown = ReconnectionState.Connected;
        private bool _reloadRoom;

        public static void Attach(IClientManager manager, Localizer texts, ILog log)
        {
            var host = new GameObject("Sincroniza Reconnection Client");
            DontDestroyOnLoad(host);
            var client = host.AddComponent<ReconnectionClient>();
            client._manager = manager;
            client._texts = texts;
            client._log = log;
            client._screen = ReconnectionScreen.Create(texts);
            client.Register();
        }

        private void Register()
        {
            _manager.StayInGameOnTimeout = true;
            _manager.ConnectionStalledEvent += OnStalled;
            _manager.ConnectionResumedEvent += OnResumed;
            _manager.ConnectEvent += () =>
            {
                _reloadRoom |= _session.State == ReconnectionState.Reconnecting;
                _session.Connected(Now);
            };
            // HKMP only times out after a stall, so a disconnect while paused is the lost session.
            _manager.DisconnectEvent += () =>
            {
                if (_session.Frozen) _session.Lost(Now);
            };
        }

        private static float Now => Time.unscaledTime;

        private void OnStalled()
        {
            if (_manager.IsHostingServer || HeroController.instance == null) return;
            _log.Warn("The server stopped answering; pausing the game until it is back.");
            _session.Stall(Now);
        }

        // The server hands a stalled scene host's room to someone else, and HKMP cannot turn a host back into a
        // client mid-room; coming back through a fresh connection makes this player a client like any newcomer.
        private void OnResumed()
        {
            if (_session.Frozen && _manager.IsSceneHost)
            {
                _log.Info("The connection came back, but this player hosted the room; reconnecting as a client.");
                _manager.Disconnect();
                return;
            }

            _session.Resume(Now);
        }

        private void Update()
        {
            if (_session.State == ReconnectionState.Connected && _shown == ReconnectionState.Connected) return;

            var now = Now;
            _session.Tick(now);
            if (_session.ShouldDropSession(now))
            {
                _log.Info("Dropping the stalled session to reconnect.");
                _manager.Disconnect();
            }

            if (_session.ShouldAttempt(now))
            {
                _log.Info($"Reconnection attempt {_session.Attempt}.");
                _manager.Reconnect();
            }

            Present(now);
        }

        private void Present(float now)
        {
            var state = _session.State;
            if (_session.Frozen)
            {
                if (!_pause.Paused)
                {
                    _pause.Pause();
                    FadeOthers(FadedAlpha);
                }

                _pause.Hold();
                _screen.ShowReconnecting(Counter(now), Leave);
            }
            else if (state != _shown)
            {
                if (state == ReconnectionState.Restored)
                {
                    _log.Info("The server answered again; the game goes on.");
                    _pause.Resume();
                    FadeOthers(1f);
                    _screen.ShowRestored();
                    if (_reloadRoom)
                    {
                        _reloadRoom = false;
                        var entrance = RoomReload.Reload();
                        if (entrance == null) _log.Warn("No entrance found to enter the room again after reconnecting.");
                        else _log.Info($"Entering {entrance} again after reconnecting.");
                    }
                }
                else if (state == ReconnectionState.Failed)
                {
                    _log.Warn("The server did not come back; returning to the menu.");
                    ReturnToMenu();
                    _screen.ShowFailed(() =>
                    {
                        _session.Reset();
                        _screen.Hide();
                    });
                }
                else
                {
                    _screen.Hide();
                }
            }

            _shown = state;
        }

        private string Counter(float now)
        {
            var elapsed = (int)_session.Elapsed(now);
            var time = $"{elapsed / 60}:{elapsed % 60:00}";
            return _session.Attempt == 0 ? time : _texts.Get("reconnect.attempt", _session.Attempt, time);
        }

        private void Leave()
        {
            _log.Info("The player left for the menu while reconnecting.");
            _session.Reset();
            _reloadRoom = false;
            ReturnToMenu();
            _screen.Hide();
        }

        private void ReturnToMenu()
        {
            _pause.Resume();
            _manager.Disconnect();
            // The save is not written: what happened while the server was away does not count.
            GameManager.instance.StartCoroutine(GameManager.instance.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
        }

        // The other players stop moving while their updates are missing; fading them says they are not live.
        private void FadeOthers(float alpha)
        {
            foreach (var player in _manager.Players)
            {
                if (!player.IsInLocalScene || player.PlayerObject == null) continue;
                foreach (var sprite in player.PlayerObject.GetComponentsInChildren<tk2dSprite>())
                {
                    var color = sprite.color;
                    sprite.color = new Color(color.r, color.g, color.b, alpha);
                }
            }
        }
    }
}
