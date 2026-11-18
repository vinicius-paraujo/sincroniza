using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Hkmp.Api.Server;
using Xunit;

namespace Sincroniza.Client.Tests.Hkmp
{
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
            var saved = test.Saved;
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
        private static object Property(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj, null);
        private sealed class Server
        {
            private readonly Assembly _assembly = typeof(IServerManager).Assembly;
            private readonly object _manager;
            private readonly Type _type;
            private readonly IDictionary _entities;
            public Server()
            {
                _type = _assembly.GetType("Hkmp.Game.Server.ServerManager", true);
                _manager = FormatterServices.GetUninitializedObject(_assembly.GetType("Hkmp.Game.Server.ModServerManager", true));
                _type.GetField("FullSynchronisation", Fields).SetValue(_manager, true);
                var playersField = _type.GetField("_playerData", Fields);
                var players = Activator.CreateInstance(playersField.FieldType);
                var player = Activator.CreateInstance(_assembly.GetType("Hkmp.Game.Server.ServerPlayerData", true),
                    new object[] { (ushort)1, "127.0.0.1", "Host", "test", null });
                player.GetType().GetProperty("CurrentScene").SetValue(player, "Fungus1_29", null);
                player.GetType().GetProperty("IsSceneHost").SetValue(player, true, null);
                players.GetType().GetMethod("TryAdd").Invoke(players, new[] { (object)(ushort)1, player });
                playersField.SetValue(_manager, players);
                var entitiesField = _type.GetField("_entityData", Fields);
                _entities = (IDictionary)Activator.CreateInstance(entitiesField.FieldType);
                entitiesField.SetValue(_manager, _entities);
            }
            public void Send(string kind)
            {
                var packet = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.ReliableEntityUpdate", true));
                packet.GetType().GetProperty("Id").SetValue(packet, (ushort)7, null);
                var types = Property(packet, "UpdateTypes");
                types.GetType().GetMethod("Add").Invoke(types, new[] { Enum.Parse(types.GetType().GetGenericArguments()[0], "Data") });
                var data = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.EntityNetworkData", true));
                var field = data.GetType().GetProperty("Type"); field.SetValue(data, Enum.Parse(field.PropertyType, kind), null);
                ((IList)Property(packet, "GenericData")).Add(data);
                // Only the sender exists, so the real server caches the packet without transport or game objects.
                _type.GetMethod("OnReliableEntityUpdate", Fields).Invoke(_manager, new[] { (object)(ushort)1, packet });
            }
            public void Active(bool active)
            {
                var packet = Activator.CreateInstance(_assembly.GetType("Hkmp.Networking.Packet.Data.ReliableEntityUpdate", true));
                packet.GetType().GetProperty("Id").SetValue(packet, (ushort)7, null);
                packet.GetType().GetProperty("IsActive").SetValue(packet, active, null);
                var types = Property(packet, "UpdateTypes");
                types.GetType().GetMethod("Add").Invoke(types, new[] { Enum.Parse(types.GetType().GetGenericArguments()[0], "Active") });
                _type.GetMethod("OnReliableEntityUpdate", Fields).Invoke(_manager, new[] { (object)(ushort)1, packet });
            }
            public IList Saved => (IList)Property(_entities.Values.Cast<object>().Single(), "GenericData");
        }
    }
}
