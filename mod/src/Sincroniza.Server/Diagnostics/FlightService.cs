using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Diagnostics;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Diagnostics
{
    /// <summary>Coordinates local captures; entity data never travels through the gameplay connection.</summary>
    public sealed class FlightService
    {
        private readonly object _sync = new object();
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly Func<double> _time;
        private readonly SceneHosts _hosts = new SceneHosts();
        private readonly Dictionary<ushort, DumpThrottle> _limits = new Dictionary<ushort, DumpThrottle>();
        private readonly Dictionary<ushort, IServerPlayer> _members = new Dictionary<ushort, IServerPlayer>();
        private readonly Dictionary<ushort, double> _lastReports = new Dictionary<ushort, double>();
        private readonly DumpThrottle _roomLimit = new DumpThrottle(10);
        private string _session = Guid.NewGuid().ToString("N");
        public FlightService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, Func<double> time = null)
        {
            _manager = manager; _sender = sender;
            var clock = Stopwatch.StartNew(); _time = time ?? (() => clock.Elapsed.TotalSeconds);
        }
        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<FlightReportPacket>(PacketId.FlightReport, Report);
            _manager.PlayerLeaveSceneEvent += p => { lock (_sync) _hosts.Remove(p.Id); };
            _manager.PlayerDisconnectEvent += p =>
            {
                lock (_sync)
                {
                    Remove(p.Id);
                }
            };
        }
        private void Remove(ushort id)
        {
            if (!_members.Remove(id)) return;
            _hosts.Remove(id); _limits.Remove(id); _lastReports.Remove(id);
            if (_members.Count == 0) { _session = Guid.NewGuid().ToString("N"); _hosts.Clear(); _roomLimit.Clear(); }
        }
        public void Report(ushort id, FlightReportPacket packet)
        {
            lock (_sync)
            {
                var player = _manager.GetPlayer(id);
                if (player == null || !FlightBuffer.Finite(packet.LocalTime) || packet.LocalTime < 0) return;
                // Stopping an in-game server can omit disconnect events. IDs can also be reused after restart.
                foreach (var stale in _members.Where(p => !ReferenceEquals(_manager.GetPlayer(p.Key), p.Value)).Select(p => p.Key).ToArray()) Remove(stale);
                _members[id] = player;
                if (!_limits.TryGetValue(id, out var limit)) _limits[id] = limit = new DumpThrottle(10);
                var now = _time();
                _sender.SendSingleData(PacketId.FlightClock, new FlightClockPacket
                {
                    Session = _session,
                    Player = id,
                    Echo = packet.LocalTime,
                    ServerTime = now
                }, id);
                if (packet.Session != _session || string.IsNullOrEmpty(player.CurrentScene) || packet.Scene != player.CurrentScene) return;
                if (_lastReports.TryGetValue(id, out var last) && packet.LocalTime <= last) return;
                _lastReports[id] = packet.LocalTime;
                _hosts.Report(id, packet.Scene, packet.IsHost, now);
                var reason = packet.Trigger;
                if (_hosts.PersistentConflict(packet.Scene, now)) reason = FlightTrigger.Divergence;
                if (reason < FlightTrigger.Mark || reason > FlightTrigger.Divergence || !limit.Allow("capture", now)) return;
                // A shared bound also prevents a crowd from producing one capture per player in the same instant.
                if (!_roomLimit.Allow("capture", now)) return;
                var peers = _manager.Players.Where(p => p.CurrentScene == player.CurrentScene).Select(p => p.Id).Take(256).ToArray();
                var capture = new FlightCapturePacket
                {
                    Session = _session,
                    Incident = Guid.NewGuid().ToString("N"),
                    Scene = player.CurrentScene,
                    Initiator = id,
                    ServerTime = now,
                    Trigger = reason,
                    Players = peers
                };
                foreach (var peer in peers) _sender.SendSingleData(PacketId.FlightCapture, capture, peer);
            }
        }
    }
}
