using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Sincroniza.Protocol;
using Xunit;

namespace Sincroniza.Client.Tests.Protocol;

public class PacketFactoryTests
{
    public static IEnumerable<object[]> AllIds() =>
        Enum.GetValues(typeof(PacketId)).Cast<PacketId>().Select(id => new object[] { id });

    // A new identifier without a factory case only fails when a peer receives it, so every value is checked here.
    [Theory]
    [MemberData(nameof(AllIds))]
    public void Every_identifier_creates_a_packet(PacketId id)
    {
        Assert.NotNull(PacketFactory.Create(id));
    }

    // Identifiers travel on the wire, so a gap or a repeated value means one was removed or renumbered.
    [Fact]
    public void Identifiers_are_unique_and_contiguous_from_zero()
    {
        var values = Enum.GetValues(typeof(PacketId)).Cast<int>().OrderBy(v => v).ToList();
        Assert.Equal(Enumerable.Range(0, values.Count), values);
    }

    // Packets that only carry the latest state may be replaced in flight; every other packet must arrive.
    private static readonly Dictionary<Type, (bool Reliable, bool DropOlder)> LatestOnly =
        new Dictionary<Type, (bool, bool)>
        {
            [typeof(PlayerCountPacket)] = (true, true),
            [typeof(FlightClockPacket)] = (false, true),
        };

    public static IEnumerable<object[]> AllPacketTypes() =>
        typeof(PacketId).Assembly.GetTypes()
            .Where(type => typeof(IPacketData).IsAssignableFrom(type) && !type.IsAbstract)
            .Select(type => new object[] { type });

    // Collections report the delivery of their content, so each packet type is checked on its own.
    [Theory]
    [MemberData(nameof(AllPacketTypes))]
    public void Every_packet_keeps_its_delivery(Type type)
    {
        var packet = (IPacketData)Activator.CreateInstance(type);
        (bool, bool) expected = LatestOnly.TryGetValue(type, out (bool Reliable, bool DropOlder) latest) ? latest : (true, false);
        Assert.Equal(expected, (packet.IsReliable, packet.DropReliableDataIfNewerExists));
    }

    // HKMP keeps one slot per identifier for single data, so two events queued before a send would leave one.
    [Theory]
    [MemberData(nameof(AllIds))]
    public void Every_event_is_read_as_a_collection(PacketId id)
    {
        IPacketData created = PacketFactory.Create(id);
        bool latestOnly = LatestOnly.ContainsKey(created.GetType());
        Assert.Equal(!latestOnly, created is RawPacketDataCollection);
    }

    // Two coins dropped in the same frame are both read back, in the order they were sent.
    [Fact]
    public void Two_coins_in_one_send_both_arrive()
    {
        var sent = new PacketDataCollection<EnemyCoinPacket>();
        sent.DataInstances.Add(new EnemyCoinPacket { Id = 7, Scene = "Crossroads_01", Value = 2 });
        sent.DataInstances.Add(new EnemyCoinPacket { Id = 8, Scene = "Crossroads_01", Value = 5 });
        Type type = typeof(IPacket).Assembly.GetType("Hkmp.Networking.Packet.Packet", true);
        var writer = (IPacket)Activator.CreateInstance(type, true);
        sent.WriteData(writer);
        byte[] bytes = (byte[])type.GetMethod("ToArray").Invoke(writer, null);

        var read = (RawPacketDataCollection)PacketFactory.Create(PacketId.EnemyCoinSpawn);
        ((IPacketData)read).ReadData((IPacket)Activator.CreateInstance(type, new object[] { bytes }));

        Assert.Equal(new uint[] { 7, 8 }, read.DataInstances.Cast<EnemyCoinPacket>().Select(coin => coin.Id));
    }

    [Fact]
    public void Unknown_identifier_is_rejected()
    {
        PacketId unknown = (PacketId)Enum.GetValues(typeof(PacketId)).Cast<int>().Max() + 1;
        Assert.Throws<ArgumentOutOfRangeException>(() => PacketFactory.Create(unknown));
    }
}
