using System;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Client.Session;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;
using Xunit;

namespace Sincroniza.Client.Tests.Session
{
    public class CombatPlayerArrivalTests
    {
        [Theory]
        [InlineData(CombatStatus.Alive)]
        [InlineData(CombatStatus.Dead)]
        [InlineData(CombatStatus.Spectating)]
        public void Server_state_is_retained_when_it_precedes_HKMP_player_creation(CombatStatus status)
        {
            Delegate receive = null;
            var receiver = Proxy<IClientAddonNetworkReceiver<PacketId>>.Create(call =>
            {
                receive = (Delegate)call.Args[1]; return null;
            });
            var players = new CombatPlayers();
            // GetPlayer returns null throughout: the authenticated state can arrive before the HKMP object.
            typeof(CombatPlayers).GetMethod("Register", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(players, new object[] { Proxy<IClientManager>.Create(_ => null), receiver });
            receive.DynamicInvoke(new CombatStatePacket { PlayerId = 7, Status = (byte)status, Sequence = 2 });
            receive.DynamicInvoke(new CombatStatePacket { PlayerId = 7, Status = (byte)CombatStatus.Alive, Sequence = 1 });
            Assert.Equal(status, players.StatusOf(7));
        }
        private sealed class Proxy<T> : RealProxy
        {
            private readonly Func<IMethodCallMessage, object> _handle;
            private Proxy(Func<IMethodCallMessage, object> handle) : base(typeof(T)) { _handle = handle; }
            public static T Create(Func<IMethodCallMessage, object> handle) => (T)new Proxy<T>(handle).GetTransparentProxy();
            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                return new ReturnMessage(_handle(call), null, 0, call.LogicalCallContext, call);
            }
        }
    }
}
