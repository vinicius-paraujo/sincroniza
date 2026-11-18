using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Newtonsoft.Json;
using Sincroniza.Core.Diagnostics;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Diagnostics
{
    public sealed class FlightRecorder : MonoBehaviour
    {
        private readonly FlightBuffer _buffer = new FlightBuffer(301);
        private readonly SessionClock _clock = new SessionClock();
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private readonly DumpThrottle _limits = new DumpThrottle(10);
        private readonly ConcurrentQueue<FlightClockPacket> _clocks = new ConcurrentQueue<FlightClockPacket>();
        private readonly ConcurrentQueue<FlightCapturePacket> _captures = new ConcurrentQueue<FlightCapturePacket>();
        private readonly ConcurrentQueue<string> _completed = new ConcurrentQueue<string>();
        private readonly string _copy = Guid.NewGuid().ToString("N");
        private string _session = Guid.NewGuid().ToString("N"), _lastIncident, _failure;
        private IClientManager _manager;
        private INetClient _network;
        private IClientAddonNetworkSender<PacketId> _sender;
        private ILog _log;
        private EntityCapture _entities;
        private FlightStore _store;
        private double _nextSample, _nextReport, _connectedAt, _lastEcho = -1;
        private int _pending, _writing;
        private ushort _player;
        private bool _online;
        private volatile bool _admitted;
        public static FlightRecorder Current { get; private set; }

        /// <summary>
        /// Off by default: sampling every room costs frame time, so only a copy with the development mod
        /// collects, and it shows that it does. The role report used to detect two hosts still runs.
        /// </summary>
        public bool Collecting
        {
            get => _collecting;
            set { if (!value) _buffer.Clear(); _collecting = value; }
        }
        private bool _collecting;
        public string LastCapture { get; private set; }
        public string Session => _session;
        public int SampleCount => _buffer.Count;
        public bool ClockReady => _clock.Ready;
        public static string Folder => Path.Combine(Path.GetDirectoryName(typeof(FlightRecorder).Assembly.Location), "flight");

        public static void Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver, ILog log)
        {
            var obj = new GameObject("Sincroniza Flight Recorder"); DontDestroyOnLoad(obj);
            var recorder = obj.AddComponent<FlightRecorder>(); Current = recorder;
            recorder._manager = api.ClientManager; recorder._network = api.NetClient; recorder._sender = sender; recorder._log = log;
            recorder._store = new FlightStore(Folder);
            try { recorder._entities = new EntityCapture(api.ClientManager); }
            catch (Exception error) { log.Warn("Flight recorder entity adapter unavailable: " + error.GetType().Name); }
            receiver.RegisterPacketHandler<FlightClockPacket>(PacketId.FlightClock, p => { if (recorder._clocks.Count < 8) recorder._clocks.Enqueue(p); });
            receiver.RegisterPacketHandler<FlightCapturePacket>(PacketId.FlightCapture, p => { if (recorder._captures.Count < 4) recorder._captures.Enqueue(p); });
            api.ClientManager.ConnectEvent += () => recorder._admitted = true;
            api.ClientManager.DisconnectEvent += () => recorder._admitted = false;
            Application.logMessageReceivedThreaded += recorder.OnLog;
            Hkmp.Logging.LogSinks.Add(new ErrorSink(recorder));
        }
        public void MarkProblem() => Request(FlightTrigger.Mark);
        private void Request(FlightTrigger reason) => Interlocked.CompareExchange(ref _pending, (int)reason, 0);
        private void OnLog(string message, string stack, LogType kind)
        {
            if (kind == LogType.Exception || kind == LogType.Assert) Request(FlightTrigger.Exception);
        }
        private void Update()
        {
            var now = _watch.Elapsed.TotalSeconds;
            var connected = _network.IsConnected && _admitted;
            if (connected != _online)
            {
                // Never mix two sessions, including reconnecting to the same server with a reused player ID.
                _online = connected; _clock.Reset(); _buffer.Clear(); _limits.Clear();
                _session = Guid.NewGuid().ToString("N"); _nextReport = 0; _lastIncident = null;
                _connectedAt = now; _lastEcho = -1;
                while (_clocks.TryDequeue(out _)) { } while (_captures.TryDequeue(out _)) { }
            }
            while (_clocks.TryDequeue(out var sync))
            {
                if (!_online || sync.Echo < _connectedAt || sync.Echo <= _lastEcho || !Guid.TryParseExact(sync.Session, "N", out _)) continue;
                _lastEcho = sync.Echo;
                if (_session != sync.Session) { _session = sync.Session; _buffer.Clear(); _clock.Reset(); }
                if (_clock.Observe(sync.Echo, now, sync.ServerTime)) _player = sync.Player;
            }
            if (_collecting && now >= _nextSample)
            {
                _nextSample = now + 0.2;
                try { Sample(now); } catch (Exception error) { _failure = "Flight sample failed: " + error.GetType().Name; Request(FlightTrigger.Exception); }
            }
            var reason = (FlightTrigger)Interlocked.Exchange(ref _pending, 0);
            if (reason != FlightTrigger.None && !_limits.Allow("request", now)) reason = FlightTrigger.None;
            if (_online && (now >= _nextReport || reason != FlightTrigger.None))
            {
                _nextReport = now + 1;
                _sender.SendSingleData(PacketId.FlightReport, new FlightReportPacket
                {
                    Session = _clock.Ready ? _session : "",
                    Scene = UnitySceneManager.GetActiveScene().name,
                    LocalTime = now,
                    IsHost = _manager.IsSceneHost,
                    Trigger = reason
                });
            }
            // A local exception must remain diagnosable even without a working server or clock.
            if (reason == FlightTrigger.Exception || ((!_online || !_clock.Ready) && reason != FlightTrigger.None)) Save(new FlightCapturePacket
            {
                Session = _session,
                Incident = Guid.NewGuid().ToString("N"),
                Scene = UnitySceneManager.GetActiveScene().name,
                Trigger = reason,
                ServerTime = _clock.Ready ? _clock.ServerTime(now) : -1,
                Initiator = _player
            }, now);
            while (Volatile.Read(ref _writing) == 0 && _captures.TryDequeue(out var capture))
            {
                if (_online && capture.Session == _session && Guid.TryParseExact(capture.Incident, "N", out _)
                    && capture.Incident != _lastIncident) Save(capture, now);
            }
            while (_completed.TryDequeue(out var path)) { LastCapture = path; _log.Info("Flight capture saved: " + Path.GetFileName(path)); }
            var failure = Interlocked.Exchange(ref _failure, null);
            if (failure != null) _log.Warn(failure);
        }
        private void Sample(double now)
        {
            var total = 0;
            var entities = _entities?.Read(out total);
            if (_entities != null && _entities.InvalidPosition) Request(FlightTrigger.Divergence);
            var hero = HeroController.instance;
            _buffer.Add(JsonConvert.SerializeObject(new
            {
                kind = "sample",
                localTime = now,
                time = _clock.Ready ? (double?)_clock.ServerTime(now) : null,
                uncertainty = _clock.Ready ? (double?)_clock.Uncertainty : null,
                scene = UnitySceneManager.GetActiveScene().name,
                isHost = _online && _manager.IsSceneHost,
                player = _player,
                x = hero == null ? 0 : hero.transform.position.x,
                y = hero == null ? 0 : hero.transform.position.y,
                entityCount = total,
                truncated = total > 256,
                adapterAvailable = _entities != null,
                entities
            }), now);
        }
        private void Save(FlightCapturePacket capture, double now)
        {
            if (!_collecting || Interlocked.CompareExchange(ref _writing, 1, 0) != 0) return;
            _lastIncident = capture.Incident;
            var frames = _buffer.Snapshot(now);
            var header = JsonConvert.SerializeObject(new
            {
                kind = "capture",
                schema = 1,
                session = capture.Session,
                incident = capture.Incident,
                copy = _copy,
                player = _player,
                initiator = capture.Initiator,
                peers = capture.Players,
                reason = capture.Trigger.ToString(),
                scene = capture.Scene,
                incidentTime = capture.ServerTime,
                capturedUtc = DateTime.UtcNow.ToString("O"),
                version = ModVersion.Current.ToString(),
                hkmp = typeof(IClientApi).Assembly.ManifestModule.ModuleVersionId,
                seconds = 60,
                sampleInterval = 0.2,
                dropped = _buffer.Dropped,
                samples = frames.Count,
                clockReady = _clock.Ready,
                uncertainty = _clock.Ready ? (double?)_clock.Uncertainty : null
            });
            Task.Run(() =>
            {
                try { _completed.Enqueue(_store.Write(capture.Session, capture.Incident, _copy, header, frames)); }
                catch (Exception error) { _failure = "Flight capture could not be saved: " + error.GetType().Name; }
                finally { Interlocked.Exchange(ref _writing, 0); }
            });
        }
        private void OnDestroy() { Application.logMessageReceivedThreaded -= OnLog; if (ReferenceEquals(Current, this)) Current = null; }
        private sealed class ErrorSink : Hkmp.Logging.ILogger
        {
            private readonly FlightRecorder _owner;
            public ErrorSink(FlightRecorder owner) => _owner = owner;
            public void Info(string message) { }
            public void Fine(string message) { }
            public void Debug(string message) { }
            public void Warn(string message) { }
            // A peer closing the connection reports a socket reset on every normal disconnect; it is not a fault.
            public void Error(string message)
            {
                if (message == null || !message.StartsWith("UDP Socket exception")) _owner.Request(FlightTrigger.Exception);
            }
        }
    }
}
