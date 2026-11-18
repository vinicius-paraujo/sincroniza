using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Hkmp.Networking.Packet;
using Sincroniza.Core.Currency;
using Sincroniza.Protocol;
using Sincroniza.Server.Barrier;
using Sincroniza.Server.Bosses;
using Sincroniza.Server.Currency;
using Sincroniza.Server.Session;
using Xunit;

namespace Sincroniza.Client.Tests.Barrier
{
    public class ArrivalTests
    {
        [Fact]
        public void A_distant_arrival_in_the_same_room_is_rejected_and_receives_the_shared_point()
        {
            var session = new Session(); session.Arrive(1);
            session.Update(2, new BarrierUpdatePacket { FightId = "test", Waiting = true, X = 40f });
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            var status = session.Sent.OfType<BarrierStatusPacket>().Last();
            Assert.True(status.HasPoint); Assert.Equal((ushort)1, status.Waiting);
            session.Update(2, new BarrierUpdatePacket { FightId = "test", Waiting = true, X = 2f });
            Assert.Single(session.Sent.OfType<BarrierReleasePacket>());
        }
        [Fact]
        public void Departing_player_cannot_rejoin_the_active_attempt_and_the_last_departure_ends_it()
        {
            var session = new Session(); session.Fights.Start("test");
            session.LeaveScene(1);
            Assert.True(session.Sent.OfType<FightStatePacket>().Last().Active);
            var roster = session.Sent.OfType<FightRosterPacket>().Last();
            Assert.DoesNotContain((ushort)1, roster.Eligible); Assert.Contains((ushort)2, roster.Eligible);
            Assert.Equal((ushort)2, roster.InitialCount);
            session.EnterScene(1, "room"); session.Fights.Report(1, Sincroniza.Core.Session.CombatStatus.Alive);
            session.Fights.SendTo(1);
            Assert.False(session.Sent.OfType<FightRosterPacket>().Last().LocalEligible);
            session.LeaveScene(2);
            Assert.False(session.Sent.OfType<FightStatePacket>().Last().Active);
            Assert.False(session.Sent.OfType<FightStatePacket>().Last().Victory);
            session.Fights.Start("test");
            Assert.True(session.Sent.OfType<FightRosterPacket>().Last().LocalEligible);
        }
        [Fact]
        public void Native_death_travel_preserves_the_remaining_combatant()
        {
            var session = new Session(); session.Fights.Start("test");
            session.Fights.Report(1, Sincroniza.Core.Session.CombatStatus.Dead); session.LeaveScene(1);
            Assert.True(session.Sent.OfType<FightStatePacket>().Last().Active);
            Assert.Single(session.Sent.OfType<FightRosterPacket>().Last().Eligible);
            session.Disconnect(2);
            Assert.False(session.Sent.OfType<FightStatePacket>().Last().Active);
        }
        [Fact]
        public void Victory_then_exit_preserves_victory()
        {
            var session = new Session(); session.Fights.Start("test"); session.End(); session.LeaveScene(1);
            Assert.True(session.Sent.OfType<FightStatePacket>().Last().Victory);
        }
        [Fact]
        public void An_enter_packet_before_the_leave_packet_withdraws_exactly_once()
        {
            var session = new Session(); session.Fights.Start("test");
            session.EnterScene(1, "outside");
            var sequence = session.Sent.OfType<FightStatePacket>().Last().Sequence;
            session.LeaveScene(1);
            Assert.Equal(sequence, session.Sent.OfType<FightStatePacket>().Last().Sequence);
            Assert.DoesNotContain((ushort)1, session.Sent.OfType<FightRosterPacket>().Last().Eligible);
        }

        [Fact]
        public void One_shared_start_waits_and_a_late_room_query_observes_it_without_arriving()
        {
            var session = new Session(); session.Arrive(1);
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            session.Sent.Clear(); session.Update(2, new BarrierUpdatePacket { FightId = "test", Query = true });
            var status = Assert.Single(session.Sent.OfType<BarrierStatusPacket>());
            Assert.Equal((ushort)1, status.Waiting);
            session.Arrive(2);
            Assert.Equal("test", Assert.Single(session.Sent.OfType<BarrierReleasePacket>()).FightId);
        }
        [Fact]
        public void A_player_in_another_room_cannot_complete_the_wait()
        {
            var session = new Session(); session.Arrive(1); session.Scenes[2] = "elsewhere"; session.Arrive(2);
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
        }
        [Fact]
        public void Leaving_the_scene_withdraws_the_arrival_before_a_later_player_arrives()
        {
            var session = new Session(); session.Arrive(1); session.LeaveScene(1); session.Arrive(2);
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            Assert.Equal((ushort)1, session.Sent.OfType<BarrierStatusPacket>().Last().Waiting);
        }
        [Fact]
        public void Cancel_then_query_does_not_restore_the_cancelled_arrival()
        {
            var session = new Session(); session.Arrive(1);
            session.Update(1, new BarrierUpdatePacket { FightId = "test", Waiting = false });
            session.Arrive(2);
            session.Update(1, new BarrierUpdatePacket { FightId = "test", Query = true });
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            Assert.Equal((ushort)1, session.Sent.OfType<BarrierStatusPacket>().Last().Waiting);
        }
        [Fact]
        public void Disconnecting_the_missing_player_releases_the_remaining_player()
        {
            var session = new Session(); session.Arrive(1); session.Disconnect(2);
            Assert.Single(session.Sent.OfType<BarrierReleasePacket>());
        }
        [Fact]
        public void Query_and_waiting_flags_round_trip_through_the_actual_packet_encoding()
        {
            var source = new BarrierUpdatePacket { FightId = "gruz-mother", Query = true, Waiting = false };
            var type = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
            var writer = (IPacket)Activator.CreateInstance(type, true); source.WriteData(writer);
            var bytes = (byte[])type.GetMethod("ToArray").Invoke(writer, null);
            var decoded = (BarrierUpdatePacket)PacketFactory.Create(PacketId.BarrierUpdate);
            decoded.ReadData((IPacket)Activator.CreateInstance(type, new object[] { bytes }));
            Assert.Equal(source.FightId, decoded.FightId); Assert.True(decoded.Query); Assert.False(decoded.Waiting);
        }
        [Fact]
        public void Restarting_the_server_without_disconnect_callbacks_drops_stale_players_and_arrivals()
        {
            var session = new Session(); session.Arrive(1);
            session.RestartWithoutDisconnectCallbacks(); session.Connect(3); session.Connect(4);
            Assert.Equal(2, session.Count.Count);
            session.Sent.Clear(); session.Arrive(3);
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            var status = session.Sent.OfType<BarrierStatusPacket>().Last();
            Assert.Equal((ushort)1, status.Waiting); Assert.Equal((ushort)2, status.Required);
            session.Arrive(4); Assert.Single(session.Sent.OfType<BarrierReleasePacket>());
        }

        [Fact]
        public void Everyone_waiting_starts_a_countdown_and_the_release_follows_when_it_ends()
        {
            var session = new Session(deferCountdowns: true); session.Arrive(1); session.Arrive(2);
            Assert.Equal(3f, Assert.Single(session.Sent.OfType<BarrierCountdownPacket>()).Seconds);
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            Assert.Single(session.Countdowns).Invoke();
            Assert.Single(session.Sent.OfType<BarrierReleasePacket>());
        }

        [Fact]
        public void A_disconnection_during_the_countdown_cancels_it_and_restarts_it_for_those_left()
        {
            var session = new Session(deferCountdowns: true); session.Connect(3);
            session.Arrive(1); session.Arrive(2); session.Arrive(3);
            session.Disconnect(3);
            var countdowns = session.Sent.OfType<BarrierCountdownPacket>().Select(p => p.Seconds).ToArray();
            Assert.Equal(new[] { 3f, 0f, 3f }, countdowns);
            // The cancelled countdown's timer must not release the restarted one early.
            session.Countdowns[0].Invoke();
            Assert.Empty(session.Sent.OfType<BarrierReleasePacket>());
            session.Countdowns[1].Invoke();
            Assert.Single(session.Sent.OfType<BarrierReleasePacket>());
        }

        [Fact]
        public void Countdown_seconds_round_trip_through_the_actual_packet_encoding()
        {
            var source = new BarrierCountdownPacket { FightId = "hornet-1", Seconds = 3f };
            var type = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
            var writer = (IPacket)Activator.CreateInstance(type, true); source.WriteData(writer);
            var bytes = (byte[])type.GetMethod("ToArray").Invoke(writer, null);
            var decoded = (BarrierCountdownPacket)PacketFactory.Create(PacketId.BarrierCountdown);
            decoded.ReadData((IPacket)Activator.CreateInstance(type, new object[] { bytes }));
            Assert.Equal("hornet-1", decoded.FightId); Assert.Equal(3f, decoded.Seconds);
        }

        [Fact]
        public void The_wallet_forgets_players_of_a_previous_session_and_still_answers_the_requester()
        {
            var session = new Session(); session.WalletHello(1); session.WalletHello(2);
            session.RestartWithoutDisconnectCallbacks(); session.Connect(3); session.Connect(4);
            session.WalletHello(3); session.WalletHello(4);
            session.SentTo.Clear();
            session.WalletRequest(4, new WalletRequestPacket { Sequence = 1, Operation = WalletOperation.Death, Currency = CurrencyKind.Geo });
            var answer = Assert.Single(session.SentTo, sent => sent.To == 4 && sent.Packet is WalletStatePacket);
            Assert.Equal(1u, ((WalletStatePacket)answer.Packet).Acknowledged);
            Assert.DoesNotContain(session.SentTo, sent => sent.To == 1 || sent.To == 2);
        }

        [Fact]
        public void Reconciled_disconnects_end_the_previous_sessions_fight_before_hello_can_restore_it()
        {
            var session = new Session(); session.Fights.Start("old");
            Assert.True(session.Sent.OfType<FightStatePacket>().Last().Active);
            session.RestartWithoutDisconnectCallbacks(); session.Connect(3);
            Assert.False(session.Sent.OfType<FightStatePacket>().Last().Active);
        }

        private sealed class Session
        {
            public readonly Dictionary<ushort, string> Scenes = new Dictionary<ushort, string> { [1] = "room", [2] = "room" };
            public readonly List<IPacketData> Sent = new List<IPacketData>();
            public readonly List<(ushort To, IPacketData Packet)> SentTo = new List<(ushort, IPacketData)>();
            private readonly Dictionary<ushort, IServerPlayer> _players = new Dictionary<ushort, IServerPlayer>();
            private Action<IServerPlayer> _leaveScene, _enterScene, _disconnect, _connect;
            public PlayerCountService Count { get; private set; }
            public FightService Fights { get; private set; }
            private Delegate _update, _end, _walletHello, _walletRequest;
            /// <summary>Countdowns not yet finished; without deferral they finish at once.</summary>
            public readonly List<Action> Countdowns = new List<Action>();
            public Session(bool deferCountdowns = false)
            {
                foreach (var id in Scenes.Keys)
                {
                    var playerId = id;
                    _players[id] = Proxy<IServerPlayer>.Create(call => call.MethodName == "get_Id" ? (object)playerId
                        : call.MethodName == "get_CurrentScene" ? Scenes[playerId] : null);
                }
                var manager = Proxy<IServerManager>.Create(call =>
                {
                    if (call.MethodName == "get_Players") return _players.Values.ToArray();
                    if (call.MethodName == "GetPlayer") return _players.TryGetValue((ushort)call.Args[0], out var p) ? p : null;
                    if (call.MethodName == "add_PlayerConnectEvent") _connect += (Action<IServerPlayer>)call.Args[0];
                    if (call.MethodName == "add_PlayerEnterSceneEvent") _enterScene += (Action<IServerPlayer>)call.Args[0];
                    if (call.MethodName == "add_PlayerLeaveSceneEvent") _leaveScene += (Action<IServerPlayer>)call.Args[0];
                    if (call.MethodName == "add_PlayerDisconnectEvent") _disconnect += (Action<IServerPlayer>)call.Args[0];
                    return null;
                });
                var sender = Proxy<IServerAddonNetworkSender<PacketId>>.Create(call =>
                {
                    // Like HKMP, sending to someone who is not connected throws.
                    if (call.Args.Length > 2 && call.Args[2] is ushort to && !_players.ContainsKey(to))
                        throw new InvalidOperationException($"Player with ID '{to}' is not connected");
                    if (call.Args.Length > 1 && call.Args[1] is IPacketData packet)
                    {
                        Sent.Add(packet);
                        if (call.Args.Length > 2 && call.Args[2] is ushort id) SentTo.Add((id, packet));
                    }
                    return null;
                });
                var receiver = Proxy<IServerAddonNetworkReceiver<PacketId>>.Create(call =>
                {
                    var type = call.MethodBase.GetGenericArguments()[0];
                    if (type == typeof(BarrierUpdatePacket)) _update = (Delegate)call.Args[1];
                    if (type == typeof(FightEndPacket)) _end = (Delegate)call.Args[1];
                    if (type == typeof(WalletHelloPacket)) _walletHello = (Delegate)call.Args[1];
                    if (type == typeof(WalletRequestPacket)) _walletRequest = (Delegate)call.Args[1];
                    return null;
                });
                var count = Count = new PlayerCountService(sender, new Log()); count.Register(manager);
                var barrier = new BarrierService(sender, count, new Log(), manager,
                    (seconds, action) => { if (deferCountdowns) Countdowns.Add(action); else action(); }); barrier.Register(receiver);
                Fights = new FightService(manager, sender, new Log()); Fights.Register(receiver, count);
                new WalletService(manager, sender, new Log()).Register(receiver);
            }
            public void RestartWithoutDisconnectCallbacks() { _players.Clear(); Scenes.Clear(); }
            public void Connect(ushort id)
            {
                Scenes[id] = "room";
                var player = Proxy<IServerPlayer>.Create(call => call.MethodName == "get_Id" ? (object)id
                    : call.MethodName == "get_CurrentScene" ? Scenes[id] : null);
                _players[id] = player; _connect(player);
            }
            public void WalletHello(ushort player) => _walletHello.DynamicInvoke(player, new WalletHelloPacket { Geo = 10 });
            public void WalletRequest(ushort player, WalletRequestPacket packet) => _walletRequest.DynamicInvoke(player, packet);
            public void Arrive(ushort player) => Update(player, new BarrierUpdatePacket { FightId = "test", Waiting = true });
            public void Update(ushort player, BarrierUpdatePacket packet) => _update.DynamicInvoke(player, packet);
            public void EnterScene(ushort player, string scene) { Scenes[player] = scene; _enterScene?.Invoke(_players[player]); }
            public void LeaveScene(ushort player) { Scenes[player] = ""; _leaveScene(_players[player]); }
            public void End() { var state = Sent.OfType<FightStatePacket>().Last(); _end.DynamicInvoke((ushort)1, new FightEndPacket { FightId = state.FightId, Instance = state.Instance }); }
            public void Disconnect(ushort player)
            {
                var entry = _players[player]; _players.Remove(player); _disconnect(entry);
            }
        }
        private sealed class Proxy<T> : RealProxy
        {
            private readonly Func<IMethodCallMessage, object> _handle;
            private Proxy(Func<IMethodCallMessage, object> handle) : base(typeof(T)) { _handle = handle; }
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
