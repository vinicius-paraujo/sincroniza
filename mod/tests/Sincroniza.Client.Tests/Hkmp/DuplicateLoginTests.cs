using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using Hkmp.Api.Server;
using Xunit;

namespace Sincroniza.Client.Tests.Hkmp;

public class DuplicateLoginTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    [Theory]
    [InlineData("Lia", "same-key")]
    [InlineData("lia", "same-key")]
    [InlineData("LIA", "different-key")]
    public void Real_HKMP_login_rejects_duplicate_names_without_touching_the_existing_session(string name, string key)
    {
        Assembly assembly = typeof(IServerManager).Assembly;
        Type type = assembly.GetType("Hkmp.Game.Server.ServerManager", true);
        object manager = FormatterServices.GetUninitializedObject(assembly.GetType("Hkmp.Game.Server.ModServerManager", true));
        foreach (string fieldName in new[] { "_banList", "_whiteList" })
        {
            FieldInfo field = type.GetField(fieldName, Flags);
            field.SetValue(manager, Activator.CreateInstance(field.FieldType, true));
        }
        // The admission rules moved into a policy that reads the manager's lists, as its constructor sets it up.
        object rules = Activator.CreateInstance(type.GetNestedType("AdmissionRules", Flags), Flags, null,
            new[] { manager }, null);
        type.GetField("_admission", Flags).SetValue(manager,
            Activator.CreateInstance(assembly.GetType("Hkmp.Game.Server.Sessions.AdmissionPolicy", true), Flags, null,
                new[] { rules }, null));
        FieldInfo fieldPlayers = type.GetField("_playerData", Flags);
        var players = (IDictionary)Activator.CreateInstance(fieldPlayers.FieldType);
        object existing = Activator.CreateInstance(assembly.GetType("Hkmp.Game.Server.ServerPlayerData", true),
            new object[] { (ushort)1, "127.0.0.1", "Lia", "same-key", null });
        players.Add((ushort)1, existing); fieldPlayers.SetValue(manager, players);
        Type clientType = assembly.GetType("Hkmp.Networking.Server.NetServerClient", true);
        object client = FormatterServices.GetUninitializedObject(clientType);
        clientType.GetField("EndPoint", Flags).SetValue(client, new IPEndPoint(IPAddress.Loopback, 1234));
        object info = Activator.CreateInstance(assembly.GetType("Hkmp.Networking.Packet.Data.ClientInfo", true));
        info.GetType().GetProperty("Username").SetValue(info, name, null);
        info.GetType().GetProperty("AuthKey").SetValue(info, key, null);
        object result = Activator.CreateInstance(assembly.GetType("Hkmp.Networking.Packet.Data.ServerInfo", true));
        type.GetMethod("OnConnectionRequest", Flags).Invoke(manager, new[] { client, info, result });
        Assert.Equal("RejectedOther", result.GetType().GetProperty("ConnectionResult").GetValue(result).ToString());
        Assert.Equal("Username already in use", result.GetType().GetProperty("ConnectionRejectedMessage").GetValue(result));
        Assert.Single(players.Keys.Cast<object>()); Assert.Same(existing, players[(ushort)1]);
    }
}
