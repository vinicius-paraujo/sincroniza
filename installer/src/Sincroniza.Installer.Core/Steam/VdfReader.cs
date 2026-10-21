using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Installer.Core.Steam
{
    /// <summary>
    /// Steam's VDF files are only needed for two flat keys, so a regex avoids a full VDF parser.
    /// </summary>
    public static class VdfReader
    {
        public static IReadOnlyList<string> LibraryPaths(string libraryFoldersVdf) =>
            Regex.Matches(libraryFoldersVdf, "\"path\"\\s+\"([^\"]+)\"")
                .Cast<Match>()
                .Select(m => m.Groups[1].Value.Replace(@"\\", @"\"))
                .ToList();

        /// <summary>Returns null on the default branch, where Steam writes an empty BetaKey or none.</summary>
        public static string BetaKey(string appManifest)
        {
            var match = Regex.Match(appManifest, "\"BetaKey\"\\s+\"([^\"]*)\"");
            return match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : null;
        }
    }
}
