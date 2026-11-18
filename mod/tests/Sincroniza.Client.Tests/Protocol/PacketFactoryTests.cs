using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet;
using Sincroniza.Protocol;
using Xunit;

namespace Sincroniza.Client.Tests.Protocol
{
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
                [typeof(CorridorStatePacket)] = (true, true),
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
            var expected = LatestOnly.TryGetValue(type, out var latest) ? latest : (true, false);
            Assert.Equal(expected, (packet.IsReliable, packet.DropReliableDataIfNewerExists));
        }

        [Fact]
        public void Unknown_identifier_is_rejected()
        {
            var unknown = (PacketId)Enum.GetValues(typeof(PacketId)).Cast<int>().Max() + 1;
            Assert.Throws<ArgumentOutOfRangeException>(() => PacketFactory.Create(unknown));
        }
    }
}
