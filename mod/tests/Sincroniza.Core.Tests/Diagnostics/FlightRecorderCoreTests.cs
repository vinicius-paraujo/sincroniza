using System.Linq;
using Sincroniza.Core.Diagnostics;
using Xunit;

namespace Sincroniza.Core.Tests.Diagnostics
{
    public class FlightRecorderCoreTests
    {
        [Fact]
        public void The_buffer_keeps_only_the_latest_samples_in_order()
        {
            var buffer = new FlightBuffer(3);
            foreach (var sample in new[] { "a", "b", "c", "d", "e" }) buffer.Add(sample);
            Assert.Equal(new[] { "c", "d", "e" }, buffer.Snapshot().ToArray());
        }

        [Fact]
        public void A_partly_filled_buffer_returns_what_it_has()
        {
            var buffer = new FlightBuffer(3);
            buffer.Add("a");
            Assert.Equal(new[] { "a" }, buffer.Snapshot().ToArray());
        }

        [Fact]
        public void The_same_reason_dumps_at_most_once_per_interval()
        {
            var throttle = new DumpThrottle(60f);
            Assert.True(throttle.Allow("exception", 0f));
            Assert.False(throttle.Allow("exception", 30f));
            Assert.True(throttle.Allow("mark", 30f));
            Assert.True(throttle.Allow("exception", 61f));
        }

        [Fact]
        public void A_second_host_in_the_same_room_is_reported_once()
        {
            var hosts = new SceneHosts();
            Assert.Empty(hosts.Report(1, "Fungus1_22", true));
            Assert.Equal(new ushort[] { 1, 2 }, hosts.Report(2, "Fungus1_22", true).ToArray());
            Assert.Empty(hosts.Report(2, "Fungus1_22", true));
        }

        [Fact]
        public void Hosts_of_different_rooms_or_a_released_role_are_not_a_conflict()
        {
            var hosts = new SceneHosts();
            hosts.Report(1, "Fungus1_22", true);
            Assert.Empty(hosts.Report(2, "Crossroads_04", true));
            hosts.Report(2, "Crossroads_04", false);
            Assert.Empty(hosts.Report(2, "Fungus1_22", false));
            Assert.Equal(new ushort[] { 1 }, hosts.HostsOf("Fungus1_22").ToArray());
        }

        [Fact]
        public void A_departed_player_is_no_longer_a_host()
        {
            var hosts = new SceneHosts();
            hosts.Report(1, "Fungus1_22", true);
            hosts.Remove(1);
            Assert.Empty(hosts.Report(2, "Fungus1_22", true));
        }
    }
}
