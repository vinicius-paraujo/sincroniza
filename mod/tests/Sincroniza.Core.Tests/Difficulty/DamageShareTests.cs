using System.Linq;
using Sincroniza.Core.Difficulty;
using Xunit;

namespace Sincroniza.Core.Tests.Difficulty
{
    public class DamageShareTests
    {
        [Fact]
        public void A_single_player_deals_full_damage()
        {
            Assert.Equal(21, new DamageShare().Apply(21, 1));
        }

        [Fact]
        public void Without_players_the_damage_is_unchanged()
        {
            Assert.Equal(21, new DamageShare().Apply(21, 0));
        }

        [Fact]
        public void Damage_is_divided_by_the_number_of_players()
        {
            Assert.Equal(10, new DamageShare().Apply(20, 2));
        }

        [Fact]
        public void Fractions_are_carried_to_the_next_hit()
        {
            var share = new DamageShare();
            Assert.Equal(1, share.Apply(5, 3));
            Assert.Equal(2, share.Apply(5, 3));
            Assert.Equal(2, share.Apply(5, 3));
        }

        [Fact]
        public void No_damage_is_lost_over_a_fight()
        {
            var share = new DamageShare();
            var total = Enumerable.Range(0, 30).Sum(_ => share.Apply(13, 3));
            Assert.Equal(130, total);
        }

        [Fact]
        public void A_change_in_players_applies_from_the_next_hit()
        {
            var share = new DamageShare();
            Assert.Equal(7, share.Apply(21, 3));
            Assert.Equal(10, share.Apply(21, 2));
        }

        [Fact]
        public void Small_hits_eventually_deal_damage()
        {
            var share = new DamageShare();
            Assert.Equal(0, share.Apply(1, 4));
            Assert.Equal(0, share.Apply(1, 4));
            Assert.Equal(0, share.Apply(1, 4));
            Assert.Equal(1, share.Apply(1, 4));
        }

        [Fact]
        public void Zero_damage_stays_zero()
        {
            Assert.Equal(0, new DamageShare().Apply(0, 2));
        }
    }
}
