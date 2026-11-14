using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Connects the held fight starts, the local player's decisions and the server's count.
    /// </summary>
    public sealed class BarrierClient {
        private readonly BarrierSession _session = new BarrierSession();
        private readonly FightStarts _starts;
        private readonly HitStartGate _hitStarts;
        private readonly HeroFreeze _freeze = new HeroFreeze();
        private readonly IWaitingIndicator _indicator;
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly IClientManager _clientManager;
        private readonly INetClient _netClient;
        private readonly System.Func<int> _playerCount;
        private readonly ILog _log;
        private readonly System.Func<bool> _spectating;
        private bool _indicatorShown;
        private readonly HashSet<string> _pending = new HashSet<string>();
        private readonly HashSet<string> _approaching = new HashSet<string>();
        private readonly Dictionary<string, Vector2> _arrivalPoints = new Dictionary<string, Vector2>();
        private string _queriedScene;
        private readonly System.Func<string, bool> _activeFight;
        private readonly Dictionary<string, Vector2> _points = new Dictionary<string, Vector2>();
        private string _settling;
        private float _settlingFor;
        private bool _pinned;
        private readonly WaitGate _gate = new WaitGate();
        private readonly WaitRetreat _retreat = new WaitRetreat();
        private readonly HashSet<HeldStart> _sensed = new HashSet<HeldStart>();

        public BarrierClient(FightStarts starts, IWaitingIndicator indicator, IClientAddonNetworkSender<PacketId> sender,
            IClientManager clientManager, INetClient netClient, System.Func<int> playerCount, ILog log,
            System.Func<bool> spectating = null, System.Func<string, bool> activeFight = null) {
            _starts = starts;
            _hitStarts = new HitStartGate(starts, IsPreparing, ConfirmHit, spectating);
            _indicator = indicator;
            _sender = sender;
            _clientManager = clientManager;
            _netClient = netClient;
            _playerCount = playerCount;
            _log = log;
            _spectating = spectating;
            _activeFight = activeFight;
        }

        public int RequiredPlayers => _playerCount();

        public string WaitingAt => _session.WaitingAt;

        /// <summary>The shared point of the fight this knight waits at, once the server knows it.</summary>
        public Vector2? SharedPoint => WaitingAt != null && _points.TryGetValue(WaitingAt, out var point) ? point : (Vector2?) null;

        private bool Connected => _netClient.IsConnected;

        /// <summary>Called with the fight id when the player gives up waiting by their own choice.</summary>
        public event System.Action<string> GaveUp;

        /// <summary>
        /// Ends this knight's wait, if it waits, and has the Helper carry it out the way a knight giving up is; one
        /// already on its way out goes on as it is.
        /// </summary>
        public void CarryOut(string fightId) {
            if (_session.WaitingAt == fightId) Apply(_session.LeaveRequested(), fightId);
            if (!_retreat.Active && Gate(fightId) != null) Retreat(fightId);
        }

        public void Register(IClientAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<BarrierStatusPacket>(PacketId.BarrierStatus, OnStatus);
            _starts.Register(TransitionReached);
            // The encounter is over without a fight, so nobody is left to wait for: the knight is let go.
            _starts.Released = fightId => _session.HasReleased(fightId);
            _starts.EndedEarly = fightId => {
                if (_session.WaitingAt == fightId) Apply(_session.LeaveRequested(), fightId);
            };
            // Another player's body in a boss's area wakes it on the scene host; only this knight is an arrival here.
            _starts.Counts = start => start.Sensor == null || !Connected || HeroController.instance == null
                || start.Holds(HeroController.instance.GetComponent<Collider2D>());
            _hitStarts.Register();
            On.HeroController.TakeDamage += (original, hero, source, side, damage, hazard) => {
                // A knight walked out after giving up is not hurt by enemies, but hazards still send it to safe ground.
                if (_retreat.Active && hazard <= 1) return;
                var health = source != null ? source.GetComponentInParent<HealthManager>() : null;
                // Replicas do not run the host's waiting FSM; use encounter readiness for both directions of damage.
                if (health == null || !BlocksDamage(health)) original(hero, source, side, damage, hazard);
            };
            // DamageEnemies emits the native waking event before applying damage. A retained hit must not kill the boss.
            On.HealthManager.TakeDamage += (original, health, hit) => {
                if (!BlocksDamage(health)) original(health, hit);
            };
            On.HealthManager.ApplyExtraDamage += (original, health, damage) => {
                if (!BlocksDamage(health)) original(health, damage);
            };
            receiver.RegisterPacketHandler<BarrierCountdownPacket>(PacketId.BarrierCountdown, packet => {
                var running = packet.Seconds > 0f;
                if (!_session.CountdownReceived(packet.FightId, running)) return;
                _log.Info($"Fight {packet.FightId}: " + (running ? $"starting in {packet.Seconds:F0} s." : "countdown cancelled."));
                // A cancellation is followed by the server's new count, which shows the wait again.
                if (running) {
                    _indicatorShown = true;
                    _indicator.Countdown(packet.Seconds);
                }
            });
            receiver.RegisterPacketHandler<BarrierReleasePacket>(PacketId.BarrierRelease, packet => {
                // Logged before any check, so a release that arrives and is not applied can be told from a lost one.
                var here = Here(packet.FightId);
                _log.Info($"Fight {packet.FightId}: release received in {UnitySceneManager.GetActiveScene().name}, here {here}, waiting at {_session.WaitingAt ?? "none"}.");
                if (here) {
                    var decision = _session.ReleaseReceived(packet.FightId);
                    if (decision != BarrierDecision.Release) _log.Info($"Fight {packet.FightId}: release not applied ({decision}).");
                    Apply(decision, packet.FightId);
                }
                _pending.Remove(packet.FightId);
            });
            _clientManager.DisconnectEvent += () => {
                _pending.Clear();
                ClearPoint();
                _arrivalPoints.Clear();
                _queriedScene = null;
                // Losing the session frees the knight, but no fight is starting, so nothing may announce one.
                HideIndicator();
                _gate.Hide();
                _retreat.Finish();
                _retreat.CancelCrossing();
                Apply(_session.Disconnected(), null);
                // A cancelled wait still owns a held boss even though the knight is no longer frozen.
                foreach (var start in _starts.Held.ToArray()) start.Hold.Release();
            };

            // The game has its own SceneManager class, so Unity's is named explicitly.
            UnitySceneManager.activeSceneChanged += (previous, _) => {
                _session.SceneChanged();
                _sensed.Clear();
                _arrivalPoints.Clear();
                ClearPoint();
                _queriedScene = null;
                // A room without an additive boss scene can load its starts before becoming active.
                _starts.RemoveScene(previous);
                _freeze.Unfreeze();
                HideIndicator();
                _gate.Hide();
                _retreat.Finish();
            };
            UnitySceneManager.sceneUnloaded += _starts.RemoveScene;
            UnitySceneManager.sceneLoaded += (scene, _) => {
                if (_spectating?.Invoke() != true) _starts.InstallIn(scene, TransitionReached);
            };

            // A dead knight cannot fight; keeping its arrival would release the others into a fight without it.
            Modding.ModHooks.BeforePlayerDeadHook += () => {
                var fightId = _session.WaitingAt;
                if (fightId != null) Apply(_session.LeaveRequested(), fightId);
            };

            BarrierInput.Attach(this);
        }

        /// <summary>Called every frame by <see cref="BarrierInput"/>.</summary>
        public void Tick(bool leavePressed) {
            _gate.Tick();
            // Giving up behind Sincroniza's gates takes the knight back to the entrance; nothing else may happen meanwhile.
            if (_retreat.Active) {
                _retreat.Tick();
                return;
            }

            if (leavePressed) {
                var fightId = _session.WaitingAt;
                Apply(_session.LeaveRequested(), fightId);
                if (fightId != null && Gate(fightId) != null) Retreat(fightId);
                if (fightId != null) GaveUp?.Invoke(fightId);
            }

            var hero = HeroController.instance;
            if (hero == null) {
                return;
            }

            Settle(hero);
            var scene = UnitySceneManager.GetActiveScene().name;
            if (Connected && hero.acceptingInput && !hero.cState.transitioning && _spectating?.Invoke() != true) {
                if (_queriedScene != scene) {
                    _queriedScene = scene;
                    foreach (var fight in _starts.InScene(scene)) {
                        _sender.SendSingleData(PacketId.BarrierUpdate,
                            new BarrierUpdatePacket { FightId = fight.Id, Query = true });
                    }
                }
                foreach (var fight in _starts.InScene(scene).Where(fight =>
                    (fight.AreaArrival && _pending.Contains(fight.Id) && (_points.ContainsKey(fight.Id) || Gated(fight.Id)))
                    || _approaching.Contains(fight.Id)).ToArray()) {
                    // A knight already counted, or one that gave up and has not walked out yet, is not a new arrival;
                    // behind gates it keeps moving inside the area and would otherwise arrive again every frame.
                    if (_session.WaitingAt == fight.Id || _session.HasLeft(fight.Id)) continue;
                    if (!Arrived(fight.Id, hero.transform.position)) continue;
                    // Behind gates a knight in the air, such as one jumping up through the floor, only passes through
                    // the area; it arrives once it stands in it.
                    if (Gated(fight.Id) && !hero.cState.onGround) continue;
                    StartReached(fight.Id);
                }
                Sense(hero);
            }

            foreach (var group in _starts.Held.ToArray().GroupBy(start => start.FightId)) {
                // Alternate entrances and inactive HKMP originals must not rearm a start the player is still touching.
                if (_session.HasLeft(group.Key) && AwayFromWait(group.Key, hero.transform.position)
                    && group.All(start => start.IsAway(hero.transform.position))) {
                    // Behind gates the others keep waiting inside, and walking back in must still count.
                    if (!Gated(group.Key)) _pending.Remove(group.Key);
                    _arrivalPoints.Remove(group.Key);
                    Apply(_session.AwayFromStart(group.Key), group.Key);
                }
            }
        }

        /// <summary>
        /// Counts this knight standing in the area that wakes a boss. Where the boss is HKMP's copy its state machine
        /// never runs, so the game would never report the knight there; the area is watched instead, on every copy
        /// alike. Each entry into the area counts once.
        /// </summary>
        private void Sense(HeroController hero) {
            var knight = hero.GetComponent<Collider2D>();
            foreach (var start in _starts.Held.Where(start => start.Sensor != null && start.CountsArrival && start.Armed).ToArray()) {
                if (!start.Holds(knight)) {
                    _sensed.Remove(start);
                    continue;
                }
                if (!_sensed.Add(start)) continue;
                if (_session.WaitingAt == start.FightId || _session.HasLeft(start.FightId) || _activeFight?.Invoke(start.FightId) == true) continue;
                _log.Info($"Fight {start.FightId}: the knight stands in {start.Sensor}; counting its arrival.");
                StartReached(start.FightId);
            }
        }

        // Reported only once settled, so the first report is a grounded, still point for everyone.
        private void Settle(HeroController hero) {
            if (_settling == null) return;
            if (_session.WaitingAt != _settling) { _settling = null; HeroWalk.Stop(); EndInward(); return; }
            var elapsed = _settlingFor;
            _settlingFor += Time.unscaledDeltaTime;
            // The area around the waiting knight can reach past a battle gate. Whoever arrives walks to the waiting
            // knight first, so the gates never close between them.
            // Behind gates the area itself is the meeting place, so nobody walks to the waiting knight.
            if (!Gated(_settling) && _points.TryGetValue(_settling, out var shared) && elapsed < WalkLimit
                && System.Math.Abs(hero.transform.position.x - shared.x) > HeroWalk.Tolerance) {
                HeroWalk.Towards(shared.x);
                if (System.Math.Abs(hero.transform.position.x - shared.x) > HeroWalk.Tolerance) return;
            }
            // A fight can begin while the knight is still outside the gates, such as on a ledge beside them. It is
            // walked inwards, never out, and the gates turn solid only once it is inside.
            // Once walking in, it goes on until its whole body is past the gate it crossed: stopped as soon as its
            // middle counts as inside, half of it would stand in the gate as it turns solid.
            if (Gated(_settling) && elapsed < WalkLimit && WaitGate.Area(Gate(_settling)) is Rect span
                && (!Arrived(_settling, hero.transform.position) || (_inward && !Clear(span, hero.transform.position.x)))) {
                if (!_inward) _log.Info($"Fight {_settling}: the knight starts outside the gates at {(Vector2) hero.transform.position}; walking it in towards x {span.center.x:F1}.");
                _inward = true;
                // Where the walk in takes the knight, twice a second, so a walk that never ends can be followed.
                if ((int) (elapsed * 2f) != (int) (_settlingFor * 2f)) _log.Info($"Fight {_settling}: walking in at {(Vector2) hero.transform.position}, grounded {hero.cState.onGround}, area from x {span.x:F2}, width {span.width:F2}, from y {span.y:F2}, height {span.height:F2}.");
                _freeze.Steer();
                HeroWalk.Towards(span.center.x);
                return;
            }
            if (_inward) _log.Info($"Fight {_settling}: walked in {(Arrived(_settling, hero.transform.position) ? "to" : "towards")} {(Vector2) hero.transform.position} after {elapsed:F2} s.");
            EndInward();
            HeroWalk.Stop();
            _freeze.Hold();
            if (!SettleRule.IsSettled(hero.cState.onGround, GroundProbe.Beneath(hero.transform.position), hero.cState.dashing, hero.cState.attacking,
                    hero.cState.recoiling, elapsed)) return;
            var fightId = _settling;
            _settling = null;
            _log.Info($"Fight {fightId}: settled after {elapsed:F2} s, grounded {hero.cState.onGround}.");
            var point = (Vector2) hero.transform.position;
            if (!Arrived(fightId, point)) { RetryArrival(fightId); return; }
            if (Gated(fightId)) {
                // The gates keep the knight inside, so it waits on its feet instead of held in place.
                _freeze.Loosen();
            } else {
                _freeze.Pin();
                _pinned = true;
            }
            // Walking away is measured from where the knight actually waits.
            _arrivalPoints[fightId] = point;
            _sender.SendSingleData(PacketId.BarrierUpdate,
                new BarrierUpdatePacket { FightId = fightId, Waiting = true, X = point.x, Y = point.y, InsideGates = Gated(fightId) });
        }

        // A knight that cannot reach the point, such as one blocked by a wall, still waits where it stopped.
        private const float WalkLimit = 4f;

        private bool _inward;

        private void EndInward() {
            if (!_inward) return;
            _inward = false;
            HeroWalk.Stop();
            HeroLock.Unlock();
            if (_settling != null && Gated(_settling)) _gate.Solid(true);
        }

        private void ClearPoint() {
            HeroWalk.Stop();
            _points.Clear();
            _approaching.Clear();
            _settling = null;
            _pinned = false;
        }

        private bool AtPoint(string fightId, Vector2 position) => !_points.TryGetValue(fightId, out var point)
            || new WaitPoint(point.x, point.y).Contains(new WaitPoint(position.x, position.y));

        // Behind gates a knight waits anywhere between them; elsewhere it waits beside whoever waited first.
        private bool Arrived(string fightId, Vector2 position) => Gated(fightId) ? _gate.Encloses(position, Gate(fightId)) : AtPoint(fightId, position);

        // A knight that gave up may take part again once it is out of the waiting area.
        private bool AwayFromWait(string fightId, Vector2 position) {
            if (Gated(fightId)) return !_gate.Encloses(position, Gate(fightId));
            return _arrivalPoints.TryGetValue(fightId, out var arrival) && Vector2.Distance(position, arrival) > 4f;
        }

        private void RetryArrival(string fightId) {
            _session.ArrivalRejected();
            _settling = null;
            _pinned = false;
            _approaching.Add(fightId);
            _freeze.Unfreeze();
            HideIndicator();
            _sender.SendSingleData(PacketId.BarrierUpdate, new BarrierUpdatePacket { FightId = fightId, Waiting = false });
        }

        private WaitGateSettings Gate(string fightId) => fightId == null ? null : _starts.Fight(fightId)?.WaitGate;

        private bool Gated(string fightId) => Gate(fightId) != null;

        private void Retreat(string fightId) {
            var gate = Gate(fightId);
            if (_retreat.Begin(gate, position => _gate.Encloses(position, gate))) _log.Info(gate.PathFor(RetreatSide.Single) != null ? "Giving up the wait: following the recorded way out of the side the knight came in from." : $"Giving up the wait: walking back towards {gate.Exit}.");
            else _log.Warn($"Wait gate exit {gate.Exit} not found; the knight stays where it gave up.");
        }

        // Far enough from the sides of the area for the knight's body and the gate's half to stay apart.
        private const float ClearOfGate = 1.2f;

        private static bool Clear(Rect span, float x) => x >= span.x + ClearOfGate && x <= span.x + span.width - ClearOfGate;

        private bool Here(string fightId) => _starts.InScene(UnitySceneManager.GetActiveScene().name).Any(fight => fight.Id == fightId);

        private bool IsPreparing(string fightId) => Connected && !_session.HasReleased(fightId)
            && (_activeFight?.Invoke(fightId) != true || _pending.Contains(fightId) || WaitingAt == fightId);

        private bool BlocksDamage(HealthManager health) {
            var fight = _hitStarts.FightFor(health.gameObject);
            return _starts.IsHeldBoss(health) || (fight != null && IsPreparing(fight.Id));
        }

        private void ConfirmHit(string fightId) => StartReached(fightId);

        private void TransitionReached(string fightId, bool countsArrival) {
            if (_starts.Fight(fightId)?.RequiresHit == true && Connected) {
                // An AI event or forwarded hit is not evidence of an action by this local player.
                if (!IsPreparing(fightId)) {
                    foreach (var start in _starts.Of(fightId).ToArray()) start.Hold.Release();
                }
                return;
            }
            StartReached(fightId, countsArrival);
        }

        private void StartReached(string fightId, bool countsArrival = true) {
            if (_spectating?.Invoke() == true || _activeFight?.Invoke(fightId) == true) {
                _log.Info($"Fight {fightId}: start reached during {(_spectating?.Invoke() == true ? "spectating" : "an active fight")}; letting it run.");
                _pending.Remove(fightId);
                foreach (var start in _starts.Of(fightId).ToArray()) start.Hold.Release();
                return;
            }
            if (!countsArrival && Connected) {
                // Dream warriors require each player's dream nail. Accepting the native dialogue is not confirmation.
                foreach (var start in _starts.Of(fightId).Where(start => !start.CountsArrival).ToArray()) start.Hold.Rearm();
                return;
            }
            // A start passed in the air counts at once: waiting for a landing would let a knight jump or fall
            // through it into the next room without ever waiting for the fight.
            // Behind gates the knight is walked in once it waits, so a start reached outside them counts at once.
            if (Connected && !Gated(fightId) && HeroController.instance != null && !Arrived(fightId, HeroController.instance.transform.position)) {
                _log.Info($"Fight {fightId}: start reached away from the waiting point; approaching.");
                _approaching.Add(fightId);
                return;
            }
            var decision = _session.StartReached(fightId, Connected);
            if (decision != BarrierDecision.Wait) _log.Info($"Fight {fightId}: start reached, decision {decision}.");
            Apply(decision, fightId);
        }

        private void OnStatus(BarrierStatusPacket packet) {
            if (packet.Waiting > 0) _pending.Add(packet.FightId);
            else _pending.Remove(packet.FightId);
            if (packet.HasPoint) _points[packet.FightId] = new Vector2(packet.X, packet.Y);
            else _points.Remove(packet.FightId);
            // A racing arrival keeps control and walks to the winning point; no packet may move the knight.
            if (_pinned && packet.HasPoint && _session.WaitingAt == packet.FightId
                && HeroController.instance != null && !AtPoint(packet.FightId, HeroController.instance.transform.position))
                RetryArrival(packet.FightId);
            if (_session.WaitingAt == packet.FightId) {
                ShowIndicator(packet.Waiting, packet.Required);
            }
            if (Gate(packet.FightId) != null && Here(packet.FightId)) {
                // Everyone in the room sees the gates while someone waits; only those waiting inside are kept in.
                if (packet.Waiting > 0) {
                    _gate.Show(packet.FightId, Gate(packet.FightId));
                    _gate.Solid(_session.WaitingAt == packet.FightId && !_retreat.Active);
                } else if (_session.WaitingAt != packet.FightId && !_gate.Closing) {
                    _gate.Hide();
                }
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
                    _approaching.Remove(fightId);
                    // A nail can reach from outside the boss collider; cancelling there must not rearm immediately.
                    if (HeroController.instance != null) _arrivalPoints[fightId] = HeroController.instance.transform.position;
                    _log.Info($"Fight {fightId}: waiting for the other players.");
                    // Someone already waits: this knight walks to them before it is held in place.
                    _freeze.Freeze(walking: _points.ContainsKey(fightId));
                    // Shown at once with the known N; the server's count follows a moment later.
                    ShowIndicator(1, _playerCount());
                    if (Gate(fightId) != null) {
                        _gate.Show(fightId, Gate(fightId));
                        // Solid only around a knight already inside; one outside is walked in first.
                        _gate.Solid(HeroController.instance != null && Arrived(fightId, HeroController.instance.transform.position));
                    }
                    _settling = fightId;
                    _settlingFor = 0f;
                    _pinned = false;
                    // A grounded, idle knight is already settled and reports in the same frame.
                    if (HeroController.instance != null) Settle(HeroController.instance);
                    break;

                case BarrierDecision.Release:
                    _log.Info($"Fight {fightId ?? "held"}: starting.");
                    _settling = null;
                    _pinned = false;
                    HeroWalk.Stop();
                    _freeze.Unfreeze();
                    if (_indicatorShown) {
                        _indicatorShown = false;
                        _indicator.FightStarting();
                    }

                    _pending.Remove(fightId ?? "");
                    // The native gates close with the fight and take over from Sincroniza's, once they have closed:
                    // they take a moment, and a knight dashing then would leave the arena.
                    _gate.HideOnceClosed(Gate(fightId));
                    _retreat.Finish();
                    if (fightId != null) _starts.ActivateHitStart(fightId);
                    foreach (var start in _starts.Held.ToArray()) {
                        if (fightId == null || start.FightId == fightId) start.Hold.Release();
                    }
                    if (fightId != null) _starts.Begin(fightId);
                    break;

                case BarrierDecision.Leave:
                    _approaching.Remove(fightId);
                    _log.Info($"Fight {fightId}: the player left the wait.");
                    _settling = null;
                    _pinned = false;
                    HeroWalk.Stop();
                    _freeze.Unfreeze();
                    HideIndicator();
                    _gate.Solid(false);
                    _sender.SendSingleData(PacketId.BarrierUpdate, new BarrierUpdatePacket { FightId = fightId, Waiting = false });
                    break;

                case BarrierDecision.Rearm:
                    foreach (var start in _starts.Of(fightId).ToArray()) {
                        start.Hold.Rearm();
                    }
                    break;
            }
        }
    }
}
