using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// A theory that is skipped, with an explanation, when the game index is not available on this machine.
    /// </summary>
    public sealed class GameIndexTheoryAttribute : TheoryAttribute
    {
        public GameIndexTheoryAttribute()
        {
            if (!GameIndex.Available)
            {
                Skip = "Game index not found. Set SincronizaGameIndex in LocalBuildProperties.props to run these tests.";
            }
        }
    }
}

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// A fact that is skipped, with an explanation, when the game index is not available on this machine.
    /// </summary>
    public sealed class GameIndexFactAttribute : FactAttribute
    {
        public GameIndexFactAttribute()
        {
            if (!GameIndex.Available)
            {
                Skip = "Game index not found. Set SincronizaGameIndex in LocalBuildProperties.props to run these tests.";
            }
        }
    }
}
