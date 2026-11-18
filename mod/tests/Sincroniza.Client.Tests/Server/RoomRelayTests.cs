using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Hkmp.Networking.Packet;
using Sincroniza.Protocol;
using Sincroniza.Server.Bosses.Fights;
using Sincroniza.Server.Helper;
using Xunit;

namespace Sincroniza.Client.Tests.Server
{
    public class RoomRelayTests
    {
        [Fact]
        public void A_helper_reaches_only_the_others_in_the_senders_room()
        {
            var room = new Room();
            new HelperService(room.Manager, room.Sender).Register(room.Receiver);
            var packet = new HelperPacket { Scene = "room" };
            room.Deliver(1, packet);
            Assert.Equal(new ushort[] { 2 }, room.Sent.Single().To);
            Assert.Equal(1, packet.Player);
        }

        [Fact]
        public void A_false_spell_reaches_only_the_others_in_the_senders_room()
        {
            var room = new Room();
            new FalseSpellService(room.Manager, room.Sender).Register(room.Receiver);
            var packet = new FalseSpellPacket { Scene = "room" };
            room.Deliver(1, packet);
            Assert.Equal(new ushort[] { 2 }, room.Sent.Single().To);
            Assert.Equal(1, packet.Player);
        }

        [Fact]
        public void Nothing_is_sent_when_no_one_else_is_in_the_room()
        {
            var room = new Room();
            new HelperService(room.Manager, room.Sender).Register(room.Receiver);
            room.Deliver(3, new HelperPacket { Scene = "other" });
            Assert.Empty(room.Sent);
        }

        // Players 1 and 2 stand in "room" and player 3 in "other".
        private sealed class Room
        {
            public readonly List<(ushort[] To, IPacketData Packet)> Sent = new List<(ushort[], IPacketData)>();
            private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();
            public IServerManager Manager { get; }
            public IServerAddonNetworkSender<PacketId> Sender { get; }
            public IServerAddonNetworkReceiver<PacketId> Receiver { get; }

            public Room()
            {
                var players = new ushort[] { 1, 2, 3 }.Select(id => Proxy<IServerPlayer>.Create(c =>
                    c.MethodName == "get_Id" ? (object)id : c.MethodName == "get_CurrentScene" ? (id == 3 ? "other" : "room") : null)).ToArray();
                Manager = Proxy<IServerManager>.Create(c => c.MethodName == "get_Players" ? players : null);
                Sender = Proxy<IServerAddonNetworkSender<PacketId>>.Create(c =>
                {
                    var to = c.Args[2] as ushort[] ?? new[] { (ushort)c.Args[2] };
                    Sent.Add((to, (IPacketData)c.Args[1]));
                    return null;
                });
                Receiver = Proxy<IServerAddonNetworkReceiver<PacketId>>.Create(c =>
                {
                    var handler = (Delegate)c.Args[1];
                    _handlers[handler.GetType().GetGenericArguments().Last()] = handler;
                    return null;
                });
            }

            public void Deliver<T>(ushort from, T packet) => _handlers[typeof(T)].DynamicInvoke(from, packet);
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
