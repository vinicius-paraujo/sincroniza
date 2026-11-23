using System.Linq;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

public sealed class TestKeysTests
{
    [Fact]
    public void A_key_has_the_length_and_characters_of_an_hkmp_key()
    {
        string key = TestKeys.For("Steam");
        Assert.Equal(TestKeys.Length, key.Length);
        Assert.All(key, character => Assert.True(char.IsLetterOrDigit(character) && character < 128));
    }

    [Fact]
    public void The_same_player_always_gets_the_same_key_and_other_players_other_keys()
    {
        Assert.Equal(TestKeys.For("Steam"), TestKeys.For("Steam"));
        string[] keys = new[] { "Gog", "Steam", "Third" }.Select(TestKeys.For).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
    }
}
