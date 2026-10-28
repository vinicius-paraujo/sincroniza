using System.IO;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Platform
{
    public class GameLaunchTests
    {
        [Fact]
        public void Steam_copy_starts_through_steam()
        {
            using (var game = new FakeGame())
            {
                Assert.Equal("steam://rungameid/367520", GameLaunch.For(game.Paths.Root).Target);
            }
        }

        [Fact]
        public void Other_copies_start_their_own_executable()
        {
            using (var game = new FakeGame(@"GOG Games\Hollow Knight", "Hollow Knight_Data", "Hollow Knight.exe"))
            {
                var launch = GameLaunch.For(game.Paths.Root);

                Assert.Equal(Path.Combine(game.Paths.Root, "Hollow Knight.exe"), launch.Target);
                Assert.Equal(game.Paths.Root, launch.WorkingDirectory);
            }
        }
    }
}
