using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Hkmp.Api.Server;
using Xunit;

namespace Sincroniza.Client.Tests.Hkmp;

public class EntityDeathSnapshotTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    [Theory]
    [InlineData("Death", true)]
    [InlineData("Health", true)]
    [InlineData("Invincibility", true)]
    [InlineData("Fsm", false)]
    public void Late_room_arrival_retains_death_and_state_but_not_one_shot_FSM_actions(string kind, bool retained)
    {
        var test = new Server();
        test.Send(kind);
        IList saved = test.Saved;
        Assert.Equal(retained ? 1 : 0, saved.Count);
        if (retained) Assert.Equal(kind, Property(saved[0], "Type").ToString());
    }
    [Fact]
    public void A_later_health_snapshot_does_not_erase_an_authorized_death()
    {
        var test = new Server(); test.Send("Death"); test.Send("Health");
        Assert.Contains(test.Saved.Cast<object>(), data => Property(data, "Type").ToString() == "Death");
    }
    [Fact]
    public void A_reactivated_entity_starts_a_new_life_without_the_previous_death()
    {
        var test = new Server(); test.Active(true); test.Send("Death"); test.Active(false);
        Assert.Contains(test.Saved.Cast<object>(), data => Property(data, "Type").ToString() == "Death");
        test.Active(true);
        Assert.DoesNotContain(test.Saved.Cast<object>(), data => Property(data, "Type").ToString() == "Death");
    }
    [Fact]
    public void Repeated_death_packets_keep_one_terminal_snapshot()
    {
        var test = new Server(); test.Send("Death"); test.Send("Death");
        Assert.Single(test.Saved.Cast<object>());
    }
    // A player that lost the scene host role keeps sending what it ran until it hears so; that state would undo the
    // new host's, so the server neither keeps nor relays it.
    [Fact]
    public void An_update_from_a_player_that_does_not_host_the_room_is_discarded()
    {
        var test = new Server(host: false); test.Send("Health"); test.Active(false);
        Assert.Equal(0, test.EntityCount);
    }
    private static object Property(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj, null);
    private sealed class Server
    {
        private readonly Assembly _assembly = typeof(IServerManager).Assembly;
        private readonly object _manager;
        private readonly Type _type;
        private readonly IDictionary _entities;
        public Server(bool host = true)
        {
            _type = _assembly.GetType("Hkmp.Game.Server.ServerManager", true);
            _manager = FormatterServices.GetUninitializedObject(_assembly.GetType("Hkmp.Game.Server.ModServerManager", true));
            _type.GetField("FullSynchronisation", Fields).SetValue(_manager, true);
            FieldInfo playersField = _type.GetField("_playerData", Fields);
            object players = Activator.CreateInstance(playersField.FieldType);
            object player = Activator.CreateInstance(_assembly.GetType("Hkmp.Game.Server.ServerPlayerData", true),
                new object[] { (ushort)1, "127.0.0.1", "Host", "test", null });
            player.GetType().GetProperty("CurrentScene").SetValue(player, "Fungus1_29", null);
            player.GetType().GetProperty("IsSceneHost").SetValue(player, host, null);
            players.GetType().GetMethod("TryAdd").Invoke(players, new[] { (object)(ushort)1, player });
            playersField.SetValue(_manager, players);
            FieldInfo entitiesField = _type.GetField("_entityData", Fields);
            _entities = (IDictionary)Activator.CreateInstance(entitiesField.FieldType);
            entitiesField.SetValue(_manager, _entities);
            // The manager is built without its constructor, so the room authorities it keeps are created here too.
            FieldInfo roomsField = _type.GetField("_rooms", Fields);
            roomsField.SetValue(_manager, Activator.CreateInstance(roomsField.FieldType));
        }
        public void Send(string kind)
        {
            object packet = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.ReliableEntityUpdate", true));
            packet.GetType().GetProperty("Id").SetValue(packet, (ushort)7, null);
            object types = Property(packet, "UpdateTypes");
            types.GetType().GetMethod("Add").Invoke(types, new[] { Enum.Parse(types.GetType().GetGenericArguments()[0], "Data") });
            object data = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.EntityNetworkData", true));
            PropertyInfo field = data.GetType().GetProperty("Type"); field.SetValue(data, Enum.Parse(field.PropertyType, kind), null);
            ((IList)Property(packet, "GenericData")).Add(data);
            // Only the sender exists, so the real server caches the packet without transport or game objects.
            _type.GetMethod("OnReliableEntityUpdate", Fields).Invoke(_manager, new[] { (object)(ushort)1, packet });
        }
        public void Active(bool active)
        {
            object packet = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.ReliableEntityUpdate", true));
            packet.GetType().GetProperty("Id").SetValue(packet, (ushort)7, null);
            packet.GetType().GetProperty("IsActive").SetValue(packet, active, null);
            object types = Property(packet, "UpdateTypes");
            types.GetType().GetMethod("Add").Invoke(types, new[] { Enum.Parse(types.GetType().GetGenericArguments()[0], "Active") });
            _type.GetMethod("OnReliableEntityUpdate", Fields).Invoke(_manager, new[] { (object)(ushort)1, packet });
        }
        public int EntityCount => _entities.Count;
        public IList Saved => (IList)Property(_entities.Values.Cast<object>().Single(), "GenericData");
    }
}
