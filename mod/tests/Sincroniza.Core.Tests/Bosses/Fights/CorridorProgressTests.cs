using Sincroniza.Core.Bosses.Fights;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Fights
{
    public class CorridorProgressTests
    {
        private static CorridorProgress Corridor() => new CorridorProgress("nosk", "Deepnest_32", 5);

        [Fact]
        public void A_gate_shuts_only_once_everyone_stands_behind_it()
        {
            var corridor = Corridor();
            corridor.Report(1, 0);
            corridor.Report(2, CorridorProgress.Outside);
            Assert.False(corridor.Update(new ushort[] { 1, 2 }));
            corridor.Report(2, 0);
            Assert.True(corridor.Update(new ushort[] { 1, 2 }));
            Assert.Equal(1, corridor.Closed);
        }

        [Fact]
        public void Gates_shut_one_stretch_at_a_time()
        {
            var corridor = Corridor();
            corridor.Report(1, 0);
            Assert.True(corridor.Update(new ushort[] { 1 }));
            Assert.False(corridor.Update(new ushort[] { 1 }));
            corridor.Report(1, 1);
            Assert.True(corridor.Update(new ushort[] { 1 }));
            Assert.Equal(2, corridor.Closed);
        }

        [Fact]
        public void A_player_never_heard_from_holds_the_gate_open()
        {
            var corridor = Corridor();
            corridor.Report(1, 0);
            Assert.False(corridor.Update(new ushort[] { 1, 2 }));
        }

        [Fact]
        public void A_player_who_left_holds_nobody_back()
        {
            var corridor = Corridor();
            corridor.Report(1, 0);
            Assert.True(corridor.Update(new ushort[] { 1 }));
        }

        [Fact]
        public void The_last_gate_is_the_end()
        {
            var corridor = new CorridorProgress("nosk", "Deepnest_32", 1);
            corridor.Report(1, 0);
            Assert.True(corridor.Update(new ushort[] { 1 }));
            corridor.Report(1, 1);
            Assert.False(corridor.Update(new ushort[] { 1 }));
        }

        [Fact]
        public void Starting_over_opens_every_gate_and_forgets_where_everyone_was()
        {
            var corridor = Corridor();
            corridor.Report(1, 0);
            corridor.Update(new ushort[] { 1 });
            corridor.StartOver();
            Assert.Equal(0, corridor.Closed);
            Assert.Equal(1u, corridor.Round);
            Assert.False(corridor.Update(new ushort[] { 1 }));
        }
    }
}
