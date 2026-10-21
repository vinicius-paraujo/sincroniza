using Sincroniza.Installer.Core.Steam;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Steam
{
    public class VdfReaderTests
    {
        [Fact]
        public void Reads_every_library_path_with_escaped_backslashes()
        {
            const string vdf = "\"libraryfolders\"\n{\n \"0\"\n {\n  \"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n }\n" +
                               " \"1\"\n {\n  \"path\"\t\t\"D:\\\\SteamLibrary\"\n }\n}";

            Assert.Equal(new[] { @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }, VdfReader.LibraryPaths(vdf));
        }

        [Fact]
        public void Reads_the_selected_beta_branch()
        {
            Assert.Equal("1.5.78.11833", VdfReader.BetaKey("\"UserConfig\"\n{\n \"BetaKey\"\t\t\"1.5.78.11833\"\n}"));
        }

        [Fact]
        public void Default_branch_has_no_beta_key()
        {
            Assert.Null(VdfReader.BetaKey("\"UserConfig\"\n{\n \"language\"\t\t\"english\"\n}"));
            Assert.Null(VdfReader.BetaKey("\"BetaKey\"\t\t\"\""));
        }
    }
}
