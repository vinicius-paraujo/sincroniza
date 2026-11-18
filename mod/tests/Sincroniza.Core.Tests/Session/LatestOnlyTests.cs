using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Session
{
    public class LatestOnlyTests
    {
        [Fact]
        public void The_first_announcement_is_accepted()
        {
            Assert.True(new LatestOnly().Accept(5));
        }

        [Fact]
        public void A_newer_announcement_is_accepted()
        {
            var latest = new LatestOnly();
            latest.Accept(1);
            Assert.True(latest.Accept(2));
        }

        [Fact]
        public void An_older_announcement_arriving_late_is_ignored()
        {
            var latest = new LatestOnly();
            latest.Accept(2);
            Assert.False(latest.Accept(1));
        }

        [Fact]
        public void A_repeated_announcement_is_ignored()
        {
            var latest = new LatestOnly();
            latest.Accept(3);
            Assert.False(latest.Accept(3));
        }

        [Fact]
        public void The_order_survives_the_counter_wrapping_around()
        {
            var latest = new LatestOnly();
            latest.Accept(uint.MaxValue);
            Assert.True(latest.Accept(0));
        }

        [Fact]
        public void A_reset_accepts_a_new_sequence_from_the_start()
        {
            var latest = new LatestOnly();
            latest.Accept(40);
            latest.Reset();
            Assert.True(latest.Accept(1));
        }
    }
}
