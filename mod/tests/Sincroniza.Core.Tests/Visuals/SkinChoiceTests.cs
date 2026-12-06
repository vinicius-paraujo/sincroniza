using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class SkinChoiceTests
{
    [Theory]
    [InlineData("3/2", 3, 2)]
    [InlineData("3", 3, 1)]
    [InlineData("0", 0, 0)]
    [InlineData("65535/12", 65535, 12)]
    public void A_skin_is_read_as_number_and_variant(string text, int skin, int variant)
    {
        Assert.True(SkinChoice.TryParse(text, out SkinChoice choice));
        Assert.Equal(new SkinChoice((ushort)skin, (byte)variant), choice);
        Assert.Equal(text.Contains("/") ? text : choice.ToString(), choice.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("3/0")]
    [InlineData("3/13")]
    [InlineData("0/1")]
    [InlineData("-1")]
    [InlineData("3/2/1")]
    [InlineData("70000")]
    [InlineData("a")]
    public void Text_that_names_no_possible_skin_is_refused(string text)
    {
        Assert.False(SkinChoice.TryParse(text, out SkinChoice choice));
        Assert.Equal(SkinChoice.Default, choice);
    }
}
