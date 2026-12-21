using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;
using Sincroniza.Server.Visuals;
using Xunit;

namespace Sincroniza.Visuals.Tests;

public sealed class VisualDeliveryTests
{
    [Fact]
    public void A_join_snapshot_and_a_live_choice_in_one_hkmp_tick_preserve_every_player()
    {
        var fixture = new Session();
        fixture.Choose(1, 1, 1);
        fixture.Choose(2, 2, 1);
        fixture.Flush();
        fixture.Service.SendTo(3);
        fixture.Choose(2, 0, 2);
        var received = new VisualRoster();
        foreach (VisualStatePacket state in fixture.Flush()) received.Set(state.Player, state.Visual, state.Hud, state.Sequence);
        Assert.Equal(new SkinChoice(1, 1), received.Get(1));
        Assert.Equal(SkinChoice.Default, received.Get(2));
        Assert.Equal(2, received.Players.Count);
    }

    [Fact]
    public void Unknown_senders_and_stale_requests_do_not_change_another_player()
    {
        var fixture = new Session();
        fixture.Choose(1, 1, 10);
        fixture.Choose(2, 2, 1);
        fixture.Flush();
        fixture.Choose(99, 2, 1);
        fixture.Choose(1, 0, 9);
        Assert.Empty(fixture.Flush());
        fixture.Service.SendTo(3);
        VisualStatePacket[] states = fixture.Flush();
        Assert.Equal(new SkinChoice(1, 1), states.Single(p => p.Player == 1).Visual);
        Assert.Equal(new SkinChoice(2, 1), states.Single(p => p.Player == 2).Visual);
    }

    [Fact]
    public void A_departed_player_is_excluded_and_a_reused_id_accepts_a_new_sequence()
    {
        var fixture = new Session();
        fixture.Choose(1, 1, 20);
        fixture.Choose(2, 2, 1);
        fixture.Flush();
        fixture.Leave(1);
        fixture.Service.SendTo(3);
        Assert.DoesNotContain(fixture.Flush(), p => p.Player == 1);
        fixture.Choose(1, 2, 1);
        Assert.Equal(new SkinChoice(2, 1), Assert.Single(fixture.Flush()).Visual);
    }

    [Fact]
    public void A_request_for_a_player_with_a_choice_is_answered_with_that_choice()
    {
        var fixture = new Session();
        fixture.Choose(1, 5, 3);
        fixture.Flush();
        fixture.Request(2, 1);
        VisualStatePacket state = Assert.Single(fixture.Flush());
        Assert.Equal((ushort)1, state.Player);
        Assert.Equal(new SkinChoice(5, 1), state.Visual);
        Assert.Equal(3u, state.Sequence);
    }

    [Fact]
    public void A_request_for_a_connected_player_without_a_choice_is_answered_with_the_game_knight_at_sequence_zero()
    {
        var fixture = new Session();
        fixture.Request(2, 1);
        VisualStatePacket state = Assert.Single(fixture.Flush());
        Assert.Equal(SkinChoice.Default, state.Visual);
        Assert.Equal(0u, state.Sequence);
    }

    [Fact]
    public void A_request_for_a_player_who_is_not_connected_is_not_answered()
    {
        var fixture = new Session();
        fixture.Request(2, 50);
        Assert.Empty(fixture.Flush());
    }

    [Fact]
    public void Visual_state_factory_reads_a_complete_hkmp_collection_from_bytes()
    {
        var outgoing = new PacketDataCollection<VisualStatePacket>();
        outgoing.DataInstances.Add(new VisualStatePacket { Player = 1, Visual = new SkinChoice(1, 1), Sequence = 7 });
        outgoing.DataInstances.Add(new VisualStatePacket { Player = 2, Visual = new SkinChoice(300, 12), Sequence = 8 });
        Type packetType = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
        var writer = (IPacket)Activator.CreateInstance(packetType, true);
        outgoing.WriteData(writer);
        byte[] bytes = (byte[])packetType.GetMethod("ToArray").Invoke(writer, null);
        Assert.Equal(26, bytes.Length); // Count plus two (player, skin, variant, HUD, sequence) entries; no image data.
        var reader = (IPacket)Activator.CreateInstance(packetType, new object[] { bytes });
        IPacketData incoming = PacketFactory.Create(PacketId.VisualState);
        incoming.ReadData(reader);
        VisualStatePacket[] states = Assert.IsType<PacketDataCollection<VisualStatePacket>>(incoming).DataInstances.Cast<VisualStatePacket>().ToArray();
        Assert.Equal(new ushort[] { 1, 2 }, states.Select(p => p.Player));
        Assert.Equal(new[] { new SkinChoice(1, 1), new SkinChoice(300, 12) }, states.Select(p => p.Visual));
        Assert.Equal(new uint[] { 7, 8 }, states.Select(p => p.Sequence));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 0)]
    [InlineData(3, 13)]
    public void A_choice_that_names_nothing_is_read_as_the_games_knight(int skin, int variant)
    {
        Type packetType = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
        var writer = (IPacket)Activator.CreateInstance(packetType, true);
        writer.Write((ushort)skin);
        writer.Write((byte)variant);
        writer.Write((ushort)skin);
        writer.Write((byte)variant);
        writer.Write(5u);
        byte[] bytes = (byte[])packetType.GetMethod("ToArray").Invoke(writer, null);
        var choice = new VisualChoicePacket();
        choice.ReadData((IPacket)Activator.CreateInstance(packetType, new object[] { bytes }));
        Assert.Equal(SkinChoice.Default, choice.Visual);
        Assert.Equal(SkinChoice.Default, choice.Hud);
        Assert.Equal(5u, choice.Sequence);
    }

    private sealed class Session
    {
        private readonly Type _bufferType = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Server.ServerUpdateManager", true);
        private object _buffer;
        private readonly Dictionary<PacketId, Delegate> _handlers = new Dictionary<PacketId, Delegate>();
        private Action<IServerPlayer> _leave;
        public VisualService Service { get; }
        public Session()
        {
            // The update manager takes the factory for its send, heartbeat and silence timers and the deadlines of
            // the connection; the thread-pool factory and the game's deadlines match a real server.
            Assembly hkmp = typeof(IPacket).Assembly;
            object timers = hkmp.GetType("Hkmp.Networking.Timing.SystemUpdateTimerFactory", true)
                .GetField("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            object timeouts = hkmp.GetType("Hkmp.Networking.Timing.ConnectionTimeouts", true)
                .GetProperty("Default", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            _buffer = Activator.CreateInstance(_bufferType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { timers, timeouts }, null);
            IServerManager manager = Proxy<IServerManager>.Create(call =>
            {
                if (call.MethodName == "TryGetPlayer") return (ushort)call.Args[0] < 10;
                if (call.MethodName == "add_PlayerDisconnectEvent") _leave += (Action<IServerPlayer>)call.Args[0];
                return null;
            });
            IServerAddonNetworkReceiver<PacketId> receiver = Proxy<IServerAddonNetworkReceiver<PacketId>>.Create(call =>
            {
                _handlers[(PacketId)call.Args[0]] = (Delegate)call.Args[1];
                return null;
            });
            IServerAddonNetworkSender<PacketId> sender = Proxy<IServerAddonNetworkSender<PacketId>>.Create(call =>
            {
                var packet = (IPacketData)call.Args[1];
                // Use HKMP's real pending-update buffer, including SingleData replacement semantics.
                if (call.MethodName.Contains("Collection"))
                    _bufferType.GetMethod("SetAddonDataAsCollection").MakeGenericMethod(packet.GetType())
                        .Invoke(_buffer, new object[] { (byte)1, (byte)PacketId.VisualState, (byte)20, packet });
                else _bufferType.GetMethod("SetAddonData").Invoke(_buffer, new object[] { (byte)1, (byte)PacketId.VisualState, (byte)20, packet });
                return null;
            });
            Service = new VisualService(sender);
            Service.Register(manager, receiver);
        }
        public void Choose(ushort player, byte visual, uint sequence) =>
            _handlers[PacketId.VisualChoice].DynamicInvoke(player, new VisualChoicePacket { Visual = visual == 0 ? SkinChoice.Default : new SkinChoice(visual, 1), Sequence = sequence });
        public void Request(ushort asker, ushort player)
        {
            _handlers[PacketId.VisualStateRequest].DynamicInvoke(asker, new VisualStateRequestPacket { Player = player });
        }
        public void Leave(ushort player) => _leave(Proxy<IServerPlayer>.Create(call => call.MethodName == "get_Id" ? (object)player : null));
        public VisualStatePacket[] Flush()
        {
            object current = _bufferType.BaseType.GetField("CurrentUpdatePacket", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_buffer);
            object[] args = new object[] { (byte)1, null };
            bool found = (bool)current.GetType().GetMethod("TryGetSendingAddonPacketData").Invoke(current, args);
            if (!found) return new VisualStatePacket[0];
            var data = (IDictionary)args[1].GetType().GetProperty("PacketData").GetValue(args[1]);
            if (!data.Contains((byte)PacketId.VisualState)) return new VisualStatePacket[0];
            object packet = data[(byte)PacketId.VisualState];
            VisualStatePacket[] result = packet is RawPacketDataCollection collection
                ? collection.DataInstances.Cast<VisualStatePacket>().ToArray() : new[] { (VisualStatePacket)packet };
            data.Clear();
            return result;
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
            try { return new ReturnMessage(_handle(call), call.Args, call.ArgCount, call.LogicalCallContext, call); }
            catch (Exception error) { return new ReturnMessage(error, call); }
        }
    }
}
