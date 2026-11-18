using System.Collections.Generic;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Difficulty;
using Xunit;

namespace Sincroniza.Core.Tests.Difficulty
{
    public class DifficultyCatalogTests
    {
        private static readonly DifficultyCatalog Catalog = new DifficultyCatalog(new BossCatalog(new[] {
            new BossFight { Id = "false-knight", Scenes = new List<string> { "Crossroads_10_boss" }, Bosses = new List<string> { "False Knight New" } },
            new BossFight { Id = "aspid-arena", Scenes = new List<string> { "Crossroads_08" } },
        }), new[] { "Zombie Guard", "Mushroom Brawler 1" });

        [Fact]
        public void A_boss_of_a_known_fight_gets_the_boss_profile()
        {
            Assert.Same(DifficultyProfile.Boss, Catalog.For("Crossroads_10_boss", "False Knight New"));
        }

        [Fact]
        public void Other_enemies_in_a_boss_room_keep_the_game_behaviour()
        {
            Assert.Null(Catalog.For("Crossroads_10_boss", "Crawler"));
        }

        [Fact]
        public void Every_enemy_in_a_closed_encounter_room_gets_the_encounter_profile()
        {
            Assert.Same(DifficultyProfile.Encounter, Catalog.For("Crossroads_08", "Spitter (3)"));
        }

        [Theory]
        [InlineData("Zombie Guard")]
        [InlineData("Zombie Guard (1)")]
        [InlineData("Zombie Guard(Clone)")]
        [InlineData("Mushroom Brawler 1")]
        public void An_elite_enemy_and_its_copies_get_the_elite_profile_anywhere(string name)
        {
            Assert.Same(DifficultyProfile.Elite, Catalog.For("Crossroads_21", name));
        }

        [Fact]
        public void A_common_enemy_outside_encounters_keeps_the_game_behaviour()
        {
            Assert.Null(Catalog.For("Crossroads_21", "Zombie Runner"));
        }

        [Fact]
        public void The_damage_curve_grows_with_the_players_and_never_helps_the_enemy()
        {
            var curve = DifficultyProfile.Elite.Curve(Adjustment.DamageTaken);
            Assert.Equal(1, curve.Factor(0));
            Assert.Equal(1, curve.Factor(1));
            Assert.Equal(2.39, curve.Factor(4), 2);
            Assert.Equal(3.08, curve.Factor(8), 2);
        }

        [Fact]
        public void Each_player_lands_fewer_hits_than_alone_as_the_group_grows()
        {
            var curve = DifficultyProfile.Boss.Curve(Adjustment.DamageTaken);
            for (var players = 2; players <= 8; players++)
            {
                Assert.True(curve.Factor(players) > curve.Factor(players - 1));
                Assert.True(curve.Factor(players) / players < curve.Factor(players - 1) / (players - 1));
            }
        }

        [Fact]
        public void Encounters_grow_half_as_fast_as_bosses()
        {
            Assert.Equal(1.69, DifficultyProfile.Encounter.Curve(Adjustment.DamageTaken).Factor(4), 2);
            Assert.Equal(1.69, DifficultyProfile.Boss.Curve(Adjustment.DamageTaken).Factor(2), 2);
        }

        [Fact]
        public void A_curve_divides_the_damage_through_the_share()
        {
            var share = new DamageShare();
            Assert.Equal(8, share.Apply(20, new LogarithmicCurve(1).Factor(4)));
        }
    }
}
