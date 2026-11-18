using Sincroniza.Core.Bosses.Fights;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Fights
{
    public class MimicDrawTests
    {
        private static readonly ushort[] Players = { 3, 7, 9 };

        [Fact]
        public void Nobody_to_draw_from_leaves_the_mimic_as_the_game_has_it()
        {
            var draw = new MimicDraw(new Random(1));
            Assert.Null(draw.For("Deepnest_31/Fake1", new ushort[0]));
            Assert.Null(draw.For("Deepnest_31/Fake1", null));
        }

        [Fact]
        public void A_mimic_keeps_its_player_for_every_game_that_asks()
        {
            var draw = new MimicDraw(new Random(1));
            var first = draw.For("Deepnest_31/Fake1", Players);
            Assert.Contains(first.Value, Players);
            Assert.All(Enumerable.Range(0, 20), _ => Assert.Equal(first, draw.For("Deepnest_31/Fake1", Players)));
        }

        [Fact]
        public void Each_mimic_is_drawn_on_its_own()
        {
            var draw = new MimicDraw(new Random(1));
            var drawn = Enumerable.Range(0, 40).Select(i => draw.For($"Deepnest_31/Fake{i}", Players).Value).Distinct().ToList();
            // With forty mimics and three players, a draw that always picked the same one would be broken.
            Assert.True(drawn.Count > 1, "every mimic took the same player");
            Assert.All(drawn, player => Assert.Contains(player, Players));
        }

        [Fact]
        public void A_player_who_left_is_replaced_by_one_still_here()
        {
            var draw = new MimicDraw(new Random(1));
            var first = draw.For("Deepnest_32/Knight Idle", Players).Value;
            draw.Forget(first);
            var remaining = Players.Where(player => player != first).ToArray();
            Assert.Contains(draw.For("Deepnest_32/Knight Idle", remaining).Value, remaining);
        }

        [Fact]
        public void A_drawn_player_missing_from_the_list_is_drawn_again_even_without_forgetting()
        {
            var draw = new MimicDraw(new Random(1));
            var first = draw.For("Deepnest_30/Fake4", Players).Value;
            var others = new List<ushort>(Players.Where(player => player != first));
            Assert.Contains(draw.For("Deepnest_30/Fake4", others).Value, others);
        }
    }
}
