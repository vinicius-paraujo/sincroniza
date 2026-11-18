using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Hkmp.Networking.Packet;
using Sincroniza.Protocol;
using Sincroniza.Server.Diagnostics;
using Xunit;

namespace Sincroniza.Client.Tests.Server
{
    public class FlightServiceTests
    {
        [Fact]
        public void A_mark_has_one_incident_and_only_reaches_players_in_the_room()
        {
            var test = new Session();
            test.Send(1); var session = test.Sent.Select(x => x.Packet).OfType<FlightClockPacket>().Last().Session;
            test.Send(1, session, FlightTrigger.Mark);
            var captures = test.Sent.Where(x => x.Packet is FlightCapturePacket).ToArray();
            Assert.Equal(new ushort[] { 1, 2 }, captures.Select(x => x.To));
            Assert.Single(captures.Select(x => ((FlightCapturePacket)x.Packet).Incident).Distinct());
            Assert.All(captures, x => Assert.Equal(new ushort[] { 1, 2 }, ((FlightCapturePacket)x.Packet).Players));
            test.Send(2, session, FlightTrigger.Mark);
            Assert.Equal(2, test.Sent.Count(x => x.Packet is FlightCapturePacket));
        }
        [Fact]
        public void Unknown_players_stale_sessions_and_forged_rooms_cannot_request_captures()
        {
            var test = new Session();
            test.Send(99); Assert.Empty(test.Sent);
            test.Send(1); var session = test.SessionId;
            test.Send(1, "old", FlightTrigger.Mark);
            test.Send(1, session, FlightTrigger.Mark, "other");
            Assert.Empty(test.Sent.Select(x => x.Packet).OfType<FlightCapturePacket>());
        }
        [Fact]
        public void Persistent_multiple_hosts_trigger_and_disconnect_clears_the_claim()
        {
            var test = new Session(); test.Send(1); var session = test.SessionId;
            test.Send(1, session, host: true); test.Send(2, session, host: true);
            test.Now = 1; test.Send(1, session, host: true); test.Send(2, session, host: true);
            Assert.Empty(test.Sent.Select(x => x.Packet).OfType<FlightCapturePacket>());
            test.Now = 2.1; test.Send(1, session, host: true);
            Assert.Equal(2, test.Sent.Count(x => x.Packet is FlightCapturePacket));
            test.Disconnect(2); test.Sent.Clear(); test.Now = 20; test.Send(1, session, host: true);
            Assert.Empty(test.Sent.Select(x => x.Packet).OfType<FlightCapturePacket>());
            test.Disconnect(1); test.Send(3);
            Assert.NotEqual(session, test.SessionId);
        }
        [Fact]
        public void Restart_without_disconnect_events_replaces_session_and_cooldown_even_with_reused_ids()
        {
            var test = new Session(); test.Send(1); var previous = test.SessionId;
            test.Send(1, previous, FlightTrigger.Mark);
            test.RestartWithoutDepartures(); test.Now = 1; test.Send(1);
            Assert.NotEqual(previous, test.SessionId);
            var current = test.SessionId; test.Sent.Clear();
            test.Send(1, current, FlightTrigger.Mark);
            Assert.Equal(2, test.Sent.Count(x => x.Packet is FlightCapturePacket));
        }
        [Fact]
        public void Packets_round_trip_through_the_real_HKMP_serializer()
        {
            var input = new FlightCapturePacket
            {
                Session = Guid.NewGuid().ToString("N"),
                Incident = Guid.NewGuid().ToString("N"),
                Scene = "Fungus1_22",
                Initiator = 2,
                ServerTime = 42.125,
                Trigger = FlightTrigger.Mark,
                Players = new ushort[] { 1, 2 }
            };
            var rawType = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
            var raw = (IPacket)Activator.CreateInstance(rawType);
            input.WriteData(raw);
            var bytes = (byte[])rawType.GetMethod("ToArray").Invoke(raw, null);
            var output = (FlightCapturePacket)PacketFactory.Create(PacketId.FlightCapture);
            output.ReadData((IPacket)Activator.CreateInstance(rawType, new object[] { bytes }));
            Assert.Equal(input.Session, output.Session); Assert.Equal(input.Incident, output.Incident);
            Assert.Equal(input.Players, output.Players); Assert.Equal(input.ServerTime, output.ServerTime);
            Assert.Equal(input.Scene, output.Scene); Assert.Equal(input.Trigger, output.Trigger);
        }
        private sealed class Session
        {
            public double Now;
            private double _sequence;
            public readonly List<(ushort To, IPacketData Packet)> Sent = new List<(ushort, IPacketData)>();
            private readonly Dictionary<ushort, IServerPlayer> _players = new Dictionary<ushort, IServerPlayer>();
            private Action<IServerPlayer> _disconnect;
            private readonly FlightService _service;
            public string SessionId => Sent.Select(x => x.Packet).OfType<FlightClockPacket>().Last().Session;
            public void RestartWithoutDepartures()
            {
                _players.Clear();
                foreach (var id in new ushort[] { 1, 2, 3 })
                {
                    var playerId = id;
                    _players[id] = Proxy<IServerPlayer>.Create(c => c.MethodName == "get_Id" ? (object)playerId : c.MethodName == "get_CurrentScene" ? (playerId == 3 ? "other" : "room") : null);
                }
            }
            public Session()
            {
                RestartWithoutDepartures();
                var manager = Proxy<IServerManager>.Create(c =>
                {
                    if (c.MethodName == "GetPlayer") return _players.TryGetValue((ushort)c.Args[0], out var p) ? p : null;
                    if (c.MethodName == "get_Players") return _players.Values.ToArray();
                    if (c.MethodName == "add_PlayerDisconnectEvent") _disconnect += (Action<IServerPlayer>)c.Args[0];
                    return null;
                });
                var sender = Proxy<IServerAddonNetworkSender<PacketId>>.Create(c => { Sent.Add(((ushort)c.Args[2], (IPacketData)c.Args[1])); return null; });
                _service = new FlightService(manager, sender, () => Now);
                _service.Register(Proxy<IServerAddonNetworkReceiver<PacketId>>.Create(c => null));
            }
            public void Send(ushort id, string session = "", FlightTrigger trigger = FlightTrigger.None, string scene = "room", bool host = false) =>
                _service.Report(id, new FlightReportPacket { Session = session, Scene = scene, Trigger = trigger, LocalTime = ++_sequence, IsHost = host });
            public void Disconnect(ushort id) { var p = _players[id]; _players.Remove(id); _disconnect(p); }
        }
        private sealed class Proxy<T> : RealProxy
        {
            private readonly Func<IMethodCallMessage, object> _handle;
            private Proxy(Func<IMethodCallMessage, object> handle) : base(typeof(T)) => _handle = handle;
            public static T Create(Func<IMethodCallMessage, object> handle) => (T)new Proxy<T>(handle).GetTransparentProxy();
            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                try { return new ReturnMessage(_handle(call), null, 0, call.LogicalCallContext, call); }
                catch (Exception error) { return new ReturnMessage(error, call); }
            }
        }
    }
}
