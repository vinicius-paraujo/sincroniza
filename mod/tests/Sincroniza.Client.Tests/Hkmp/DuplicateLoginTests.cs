using System;
using System.Collections;
using System.Net;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Hkmp.Api.Server;
using Xunit;

namespace Sincroniza.Client.Tests.Hkmp
{
    public class DuplicateLoginTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        [Theory]
        [InlineData("Lia", "same-key")]
        [InlineData("lia", "same-key")]
        [InlineData("LIA", "different-key")]
        public void Real_HKMP_login_rejects_duplicate_names_without_touching_the_existing_session(string name, string key)
        {
            var assembly = typeof(IServerManager).Assembly;
            var type = assembly.GetType("Hkmp.Game.Server.ServerManager", true);
            var manager = FormatterServices.GetUninitializedObject(assembly.GetType("Hkmp.Game.Server.ModServerManager", true));
            foreach (var fieldName in new[] { "_banList", "_whiteList" })
            {
                var field = type.GetField(fieldName, Flags);
                field.SetValue(manager, Activator.CreateInstance(field.FieldType, true));
            }
            var fieldPlayers = type.GetField("_playerData", Flags);
            var players = (IDictionary)Activator.CreateInstance(fieldPlayers.FieldType);
            var existing = Activator.CreateInstance(assembly.GetType("Hkmp.Game.Server.ServerPlayerData", true),
                new object[] { (ushort)1, "127.0.0.1", "Lia", "same-key", null });
            players.Add((ushort)1, existing); fieldPlayers.SetValue(manager, players);
            var clientType = assembly.GetType("Hkmp.Networking.Server.NetServerClient", true);
            var client = FormatterServices.GetUninitializedObject(clientType);
            clientType.GetField("EndPoint", Flags).SetValue(client, new IPEndPoint(IPAddress.Loopback, 1234));
            var info = Activator.CreateInstance(assembly.GetType("Hkmp.Networking.Packet.Data.ClientInfo", true));
            info.GetType().GetProperty("Username").SetValue(info, name, null);
            info.GetType().GetProperty("AuthKey").SetValue(info, key, null);
            var result = Activator.CreateInstance(assembly.GetType("Hkmp.Networking.Packet.Data.ServerInfo", true));
            type.GetMethod("OnConnectionRequest", Flags).Invoke(manager, new[] { client, info, result });
            Assert.Equal("RejectedOther", result.GetType().GetProperty("ConnectionResult").GetValue(result).ToString());
            Assert.Equal("Username already in use", result.GetType().GetProperty("ConnectionRejectedMessage").GetValue(result));
            Assert.Single(players.Keys.Cast<object>()); Assert.Same(existing, players[(ushort)1]);
        }
    }
}
