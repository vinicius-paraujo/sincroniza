using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Connects the held fight starts, the local player's decisions and the server's count.
    /// </summary>
    public sealed class BarrierClient {
        private readonly BarrierSession _session = new BarrierSession();
        private readonly FightStarts _starts;
        private readonly HeroFreeze _freeze = new HeroFreeze();
        private readonly IWaitingIndicator _indicator;
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly IClientManager _clientManager;
        private readonly INetClient _netClient;
        private readonly System.Func<int> _playerCount;
        private readonly ILog _log;
        private readonly System.Func<bool> _spectating;
        private bool _indicatorShown;

        public BarrierClient(FightStarts starts, IWaitingIndicator indicator, IClientAddonNetworkSender<PacketId> sender,
            IClientManager clientManager, INetClient netClient, System.Func<int> playerCount, ILog log,
            System.Func<bool> spectating = null) {
            _starts = starts;
            _indicator = indicator;
            _sender = sender;
            _clientManager = clientManager;
            _netClient = netClient;
            _playerCount = playerCount;
            _log = log;
            _spectating = spectating;
        }

        private bool Connected => _netClient.IsConnected;

        public void Register(IClientAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<BarrierStatusPacket>(PacketId.BarrierStatus, OnStatus);
            receiver.RegisterPacketHandler<BarrierReleasePacket>(PacketId.BarrierRelease, packet => Apply(_session.ReleaseReceived(packet.FightId), packet.FightId));
            _clientManager.DisconnectEvent += () => Apply(_session.Disconnected(), null);

            // The game has its own SceneManager class, so Unity's is named explicitly.
            UnitySceneManager.activeSceneChanged += (previous, _) => {
                _session.SceneChanged();
                // A room without an additive boss scene can load its starts before becoming active.
                _starts.RemoveScene(previous);
                _freeze.Unfreeze();
                HideIndicator();
            };
            UnitySceneManager.sceneUnloaded += _starts.RemoveScene;
            UnitySceneManager.sceneLoaded += (scene, _) => {
                if (_spectating?.Invoke() != true) _starts.InstallIn(scene, StartReached);
            };

            BarrierInput.Attach(this);
        }

        /// <summary>Called every frame by <see cref="BarrierInput"/>.</summary>
        public void Tick(bool leavePressed) {
            if (leavePressed) {
                var fightId = _session.WaitingAt;
                Apply(_session.LeaveRequested(), fightId);
            }

            var hero = HeroController.instance;
            if (hero == null) {
                return;
            }

            foreach (var start in _starts.Held) {
                if (_session.HasLeft(start.FightId) && start.IsAway(hero.transform.position)) {
                    Apply(_session.AwayFromStart(start.FightId), start.FightId);
                }
            }
        }

        private void StartReached(string fightId) => Apply(_session.StartReached(fightId, Connected), fightId);

        private void OnStatus(BarrierStatusPacket packet) {
            if (_session.WaitingAt == packet.FightId) {
                ShowIndicator(packet.Waiting, packet.Required);
            }
        }

        private void ShowIndicator(int waiting, int required) {
            _indicatorShown = true;
            _indicator.Show(waiting, required);
        }

        private void HideIndicator() {
            if (_indicatorShown) {
                _indicatorShown = false;
                _indicator.Hide();
            }
        }

        private void Apply(BarrierDecision decision, string fightId) {
            switch (decision) {
                case BarrierDecision.Wait:
                    _log.Info($"Fight {fightId}: waiting for the other players.");
                    _freeze.Freeze();
                    // Shown at once with the known N; the server's count follows a moment later.
                    ShowIndicator(1, _playerCount());
                    _sender.SendSingleData(PacketId.BarrierUpdate, new BarrierUpdatePacket { FightId = fightId, Waiting = true });
                    break;

                case BarrierDecision.Release:
                    _log.Info($"Fight {fightId ?? "held"}: starting.");
                    _freeze.Unfreeze();
                    if (_indicatorShown) {
                        _indicatorShown = false;
                        _indicator.FightStarting();
                    }

                    foreach (var start in _starts.Held) {
                        if (fightId == null || start.FightId == fightId) start.Hold.Release();
                    }
                    break;

                case BarrierDecision.Leave:
                    _log.Info($"Fight {fightId}: the player left the wait.");
                    _freeze.Unfreeze();
                    HideIndicator();
                    _sender.SendSingleData(PacketId.BarrierUpdate, new BarrierUpdatePacket { FightId = fightId, Waiting = false });
                    break;

                case BarrierDecision.Rearm:
                    foreach (var start in _starts.Of(fightId)) {
                        start.Hold.Rearm();
                    }
                    break;
            }
        }
    }
}
