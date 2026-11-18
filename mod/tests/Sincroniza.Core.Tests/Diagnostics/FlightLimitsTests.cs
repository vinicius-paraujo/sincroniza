using System;
using System.IO;
using System.Linq;
using Sincroniza.Core.Diagnostics;
using Xunit;

namespace Sincroniza.Core.Tests.Diagnostics
{
    public class FlightLimitsTests
    {
        [Fact]
        public void Expiry_is_time_based_even_when_sampling_stops()
        {
            var buffer = new FlightBuffer(301);
            buffer.Add("old", 0); buffer.Add("edge", 1); buffer.Add("new", 60);
            Assert.Equal(new[] { "edge", "new" }, buffer.Snapshot(61));
            Assert.Empty(buffer.Snapshot(121));
        }
        [Fact]
        public void Large_rooms_are_bounded_and_snapshots_are_independent()
        {
            var buffer = new FlightBuffer(10, 60, 6);
            buffer.Add("aaa", 0); var snapshot = buffer.Snapshot();
            buffer.Add("bbbb", 1); buffer.Add("oversized", 2);
            Assert.Equal(new[] { "aaa" }, snapshot);
            Assert.Equal(new[] { "bbbb" }, buffer.Snapshot());
            Assert.Equal(4, buffer.Characters); Assert.Equal(2, buffer.Dropped);
        }
        [Fact]
        public void Clock_alignment_does_not_depend_on_machine_wall_clocks()
        {
            var clock = new SessionClock();
            Assert.True(clock.Observe(1000, 1000.2, 20.1));
            Assert.InRange(clock.ServerTime(1001), 20.999, 21.001);
            Assert.InRange(clock.Uncertainty, .099, .101);
            Assert.False(clock.Observe(3, 2, 5));
            Assert.False(clock.Observe(0, 1, double.NaN));
            clock.Reset(); Assert.False(clock.Ready);
        }
        [Fact]
        public void Handover_overlap_and_stale_claims_do_not_trigger_a_conflict()
        {
            var hosts = new SceneHosts();
            hosts.Report(1, "room", true, 0); hosts.Report(2, "room", true, 0);
            Assert.False(hosts.PersistentConflict("room", 0));
            hosts.Report(1, "room", false, 1);
            Assert.False(hosts.PersistentConflict("room", 2));
            hosts.Report(1, "room", true, 4); hosts.Report(2, "room", true, 4);
            Assert.False(hosts.PersistentConflict("room", 4));
            hosts.Report(1, "room", true, 6); hosts.Report(2, "room", true, 6);
            Assert.True(hosts.PersistentConflict("room", 6));
            Assert.False(hosts.PersistentConflict("room", 10));
        }
        [Fact]
        public void A_departure_breaks_the_conflict_duration_even_if_another_host_arrives_immediately()
        {
            var hosts = new SceneHosts();
            hosts.Report(1, "room", true, 0); hosts.Report(2, "room", true, 0);
            Assert.False(hosts.PersistentConflict("room", 0));
            hosts.Remove(2); hosts.Report(3, "room", true, 2);
            Assert.False(hosts.PersistentConflict("room", 2));
        }
        [Fact]
        public void Retention_deletes_only_recorder_files_and_rejects_path_injection()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var sentinel = Path.Combine(root, "keep.txt"); File.WriteAllText(sentinel, "keep");
                var store = new FlightStore(root, 2, 10000);
                var session = Guid.NewGuid().ToString("N"); var copy = Guid.NewGuid().ToString("N");
                for (var i = 0; i < 4; i++) store.Write(session, Guid.NewGuid().ToString("N"), copy, "{}", new[] { "{}" });
                Assert.Equal(2, Directory.GetFiles(root, "*.flight.jsonl", SearchOption.AllDirectories).Length);
                Assert.True(File.Exists(sentinel));
                Assert.Empty(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories));
                Assert.Throws<ArgumentException>(() => store.Write("../escape", session, copy, "{}", new string[0]));
            }
            finally { Directory.Delete(root, true); }
        }
        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Invalid_capacity_is_rejected(int capacity) => Assert.Throws<ArgumentOutOfRangeException>(() => new FlightBuffer(capacity));
    }
}
