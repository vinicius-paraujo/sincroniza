using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class LegacySkinNumberTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_two_skins_that_were_built_in_keep_their_numbers(byte number)
    {
        Assert.Equal(new SkinChoice(number, 1), LegacySkinNumber.ToChoice(number));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(14)]
    [InlineData(255)]
    public void Other_numbers_go_back_to_the_game_knight(byte number)
    {
        Assert.Equal(SkinChoice.Default, LegacySkinNumber.ToChoice(number));
    }
}
