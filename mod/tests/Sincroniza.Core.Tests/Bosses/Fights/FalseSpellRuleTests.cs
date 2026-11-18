using Sincroniza.Core.Bosses.Fights;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Fights
{
    public class FalseSpellRuleTests
    {
        [Fact]
        public void A_living_knight_in_the_room_takes_its_spell_shown_or_not()
        {
            Assert.True(FalseSpellRule.TakesSpell(inRoom: true, spectating: false, spellTaken: false));
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, true, false)]
        [InlineData(true, false, true)]
        public void Others_away_watching_or_with_the_spell_taken_do_not(bool inRoom, bool spectating, bool taken)
        {
            Assert.False(FalseSpellRule.TakesSpell(inRoom, spectating, taken));
        }

        [Fact]
        public void Only_a_watching_room_host_starts_the_second_form_itself()
        {
            Assert.True(FalseSpellRule.StartsSecondForm(inRoom: true, spectating: true, sceneHost: true));
            Assert.False(FalseSpellRule.StartsSecondForm(inRoom: true, spectating: false, sceneHost: true));
            Assert.False(FalseSpellRule.StartsSecondForm(inRoom: true, spectating: true, sceneHost: false));
            Assert.False(FalseSpellRule.StartsSecondForm(inRoom: false, spectating: true, sceneHost: true));
        }
    }
}
