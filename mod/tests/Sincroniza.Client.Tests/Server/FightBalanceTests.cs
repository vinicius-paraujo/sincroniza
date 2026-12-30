using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;
using Sincroniza.Server.Barrier;
using Sincroniza.Server.Bosses;
using Sincroniza.Server.Session;
using Xunit;

namespace Sincroniza.Client.Tests.Server;

/// <summary>The wait and the fights of a whole server, with players moving between rooms.</summary>
public class FightBalanceTests
{
    [Fact]
    public void By_room_a_fight_does_not_wait_for_players_elsewhere()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "arena"); game.Enter(2, "town"); game.Enter(3, "town");
        game.Arrive(1, "fight");
        game.EndCountdowns();
        FightRosterPacket roster = game.Roster("arena");
        Assert.True(roster.Active);
        Assert.Equal(1, roster.InitialCount);
        Assert.Equal(new ushort[] { 1 }, roster.Eligible);
    }

    [Fact]
    public void Globally_a_fight_waits_for_everyone_connected()
    {
        var game = new Game(byRoom: false);
        game.Enter(1, "arena"); game.Enter(2, "arena"); game.Enter(3, "town");
        game.Arrive(1, "fight"); game.Arrive(2, "fight");
        game.EndCountdowns();
        Assert.Null(game.Roster("arena"));
        Assert.Equal(3, game.Last<BarrierStatusPacket>().Required);
        game.Enter(3, "arena"); game.Arrive(3, "fight");
        game.EndCountdowns();
        Assert.Equal(3, game.Roster("arena").InitialCount);
    }

    [Fact]
    public void By_room_whoever_enters_during_the_countdown_is_waited_for()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "arena"); game.Enter(2, "town");
        game.Arrive(1, "fight");
        game.Enter(2, "arena");
        game.EndCountdowns();
        Assert.Null(game.Roster("arena"));
        Assert.Equal(2, game.Last<BarrierStatusPacket>().Required);
        game.Arrive(2, "fight");
        game.EndCountdowns();
        Assert.Equal(2, game.Roster("arena").InitialCount);
    }

    [Fact]
    public void By_room_a_wait_goes_on_when_the_one_missing_leaves_the_room_or_the_game()
    {
        foreach (bool disconnects in new[] { false, true })
        {
            var game = new Game(byRoom: true);
            game.Enter(1, "arena"); game.Enter(2, "arena");
            game.Arrive(1, "fight");
            game.EndCountdowns();
            Assert.Null(game.Roster("arena"));
            if (disconnects) game.Disconnect(2); else game.Enter(2, "town");
            game.EndCountdowns();
            Assert.Equal(1, game.Roster("arena").InitialCount);
        }
    }

    [Fact]
    public void Two_rooms_fight_at_the_same_time_and_end_on_their_own()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "arena"); game.Enter(2, "arena"); game.Enter(3, "cave");
        game.Arrive(1, "fight"); game.Arrive(2, "fight"); game.Arrive(3, "other");
        game.EndCountdowns();
        Assert.True(game.Roster("arena").Active);
        Assert.True(game.Roster("cave").Active);

        // A player of one room cannot end the fight of the other.
        game.Deliver(3, new FightEndPacket { FightId = "fight", Instance = game.Roster("arena").Instance });
        Assert.True(game.Roster("arena").Active);
        game.Deliver(3, new FightEndPacket { FightId = "other", Instance = game.Roster("cave").Instance });
        Assert.False(game.Roster("cave").Active);
        Assert.True(game.State("cave").Victory);
        Assert.True(game.Roster("arena").Active);
    }

    [Fact]
    public void The_balance_stays_as_the_fight_began_whoever_comes_or_goes()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "arena"); game.Enter(2, "arena"); game.Enter(3, "town");
        game.Arrive(1, "fight"); game.Arrive(2, "fight");
        game.EndCountdowns();
        game.Enter(3, "arena");
        Assert.Equal(new ushort[] { 1, 2 }, game.Roster("arena").Eligible);
        Assert.Equal(2, game.Roster("arena").InitialCount);
        game.Enter(2, "town");
        Assert.Equal(new ushort[] { 1 }, game.Roster("arena").Eligible);
        Assert.Equal(2, game.Roster("arena").InitialCount);
        game.Report(1, CombatStatus.Dead);
        Assert.False(game.Roster("arena").Active);
        Assert.False(game.State("arena").Victory);
    }

    [Fact]
    public void An_arrival_reported_before_the_old_room_is_left_keeps_the_player_in_its_fight()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "town");
        game.Enter(1, "arena", leaves: false);
        game.Arrive(1, "fight");
        game.Leave(1);
        game.EndCountdowns();
        Assert.True(game.Roster("arena").Active);
    }

    [Fact]
    public void Stopping_the_server_closes_the_fights_of_every_room()
    {
        var game = new Game(byRoom: true);
        game.Enter(1, "arena"); game.Enter(2, "cave");
        game.Arrive(1, "fight"); game.Arrive(2, "other");
        game.EndCountdowns();
        game.Stopped = true;
        game.Disconnect(1); game.Disconnect(2);
        game.Stopped = false;
        int sent = game.Count<FightRosterPacket>();
        game.Enter(3, "town");
        game.Hello(3);
        Assert.Equal(sent, game.Count<FightRosterPacket>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stopping_the_server_empties_the_waits(bool byRoom)
    {
        var game = new Game(byRoom);
        game.Enter(1, "arena"); game.Enter(2, "arena");
        game.Arrive(1, "fight");
        game.Stopped = true;
        game.Disconnect(2); game.Disconnect(1);
        game.Stopped = false;
        game.Enter(3, "arena");
        game.Arrive(3, "fight");
        Assert.Equal(new ushort[] { 3 }, game.Last<BarrierStatusPacket>().Arrived);
    }

    private sealed class Game
    {
        /// <summary>Whether sending fails, as in HKMP while its server stops.</summary>
        public bool Stopped { get; set; }

        private readonly Dictionary<ushort, string> _scenes = new Dictionary<ushort, string>();
        private readonly Dictionary<ushort, IServerPlayer> _players = new Dictionary<ushort, IServerPlayer>();
        private readonly Dictionary<string, Delegate> _events = new Dictionary<string, Delegate>();
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();
        private readonly List<IPacketData> _sent = new List<IPacketData>();
        private readonly List<Action> _scheduled = new List<Action>();
        private readonly FightService _fights;

        public Game(bool byRoom)
        {
            IServerSettings settings = Proxy<IServerSettings>.Create(c => c.MethodName == "get_BalanceFightsByRoom" ? (object)byRoom : null);
            IServerManager manager = Proxy<IServerManager>.Create(c =>
            {
                if (c.MethodName.StartsWith("add_", StringComparison.Ordinal))
                {
                    string name = c.MethodName.Substring(4);
                    _events.TryGetValue(name, out Delegate known);
                    _events[name] = Delegate.Combine(known, (Delegate)c.Args[0]);
                    return null;
                }
                switch (c.MethodName)
                {
                    case "get_Players": return _players.Values.ToArray();
                    case "get_ServerSettings": return settings;
                    case "GetPlayer": return _players.TryGetValue((ushort)c.Args[0], out IServerPlayer player) ? player : null;
                    default: return null;
                }
            });
            IServerAddonNetworkSender<PacketId> sender = Proxy<IServerAddonNetworkSender<PacketId>>.Create(c =>
            {
                if (Stopped) throw new InvalidOperationException("NetServer is not started, cannot send data");
                _sent.Add((IPacketData)c.Args[1]);
                return null;
            });
            IServerAddonNetworkReceiver<PacketId> receiver = Proxy<IServerAddonNetworkReceiver<PacketId>>.Create(c =>
            {
                var handler = (Delegate)c.Args[1];
                _handlers[handler.GetType().GetGenericArguments().Last()] = handler;
                return null;
            });
            ILog log = Proxy<ILog>.Create(_ => null);
            var count = new PlayerCountService(sender, log);
            count.Register(manager);
            var barrier = new BarrierService(sender, count, log, manager, (_, action) => _scheduled.Add(action));
            barrier.Register(receiver);
            _fights = new FightService(manager, sender, log);
            _fights.Register(receiver, count);
            barrier.FightStarted += _fights.Start;
        }

        public void Enter(ushort id, string scene, bool leaves = true)
        {
            if (!_players.ContainsKey(id))
            {
                _players[id] = Proxy<IServerPlayer>.Create(c =>
                    c.MethodName == "get_Id" ? (object)id : c.MethodName == "get_CurrentScene" ? _scenes[id] : null);
                _scenes[id] = "";
                Raise("PlayerConnectEvent", id);
            }
            else if (leaves)
            {
                _scenes[id] = "";
                Leave(id);
            }
            _scenes[id] = scene;
            Raise("PlayerEnterSceneEvent", id);
        }

        public void Leave(ushort id) => Raise("PlayerLeaveSceneEvent", id);

        public void Disconnect(ushort id)
        {
            IServerPlayer player = _players[id];
            _players.Remove(id);
            _events["PlayerDisconnectEvent"].DynamicInvoke(player);
        }

        public void Arrive(ushort id, string fightId) =>
            Deliver(id, new BarrierUpdatePacket { FightId = fightId, Waiting = true, X = 1f, Y = 1f });

        public void Report(ushort id, CombatStatus status) => _fights.Report(id, status);

        public void Deliver<T>(ushort from, T packet) => _handlers[typeof(T)].DynamicInvoke(from, packet);

        public void EndCountdowns()
        {
            foreach (Action action in _scheduled.ToArray()) action();
            _scheduled.Clear();
        }

        public void Hello(ushort id) => _fights.SendTo(id);

        public int Count<T>() => Packets<T>().Count();

        public T Last<T>() => Packets<T>().Last();

        public FightRosterPacket Roster(string scene) => Packets<FightRosterPacket>().LastOrDefault(packet => packet.Scene == scene);

        public FightStatePacket State(string scene) => Packets<FightStatePacket>().Last(packet => packet.Scene == scene);

        private IEnumerable<T> Packets<T>() => _sent.OfType<T>();

        private void Raise(string name, ushort id) => _events[name].DynamicInvoke(_players[id]);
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
