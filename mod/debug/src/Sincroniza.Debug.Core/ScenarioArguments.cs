using System;
using System.Collections.Generic;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// Reads the scenario path from the game's command line. Without the argument the mod stays idle,
    /// so normal play is never affected.
    /// </summary>
    public static class ScenarioArguments
    {
        public const string Name = "--sincroniza-scenario";
        public const string SessionName = "--sincroniza-session";

        public static bool TryFind(IReadOnlyList<string> args, out string path) => Find(args, Name, out path);
        public static bool TryFindSession(IReadOnlyList<string> args, out string path) => Find(args, SessionName, out path);

        private static bool Find(IReadOnlyList<string> args, string name, out string path)
        {
            path = null;
            for (var i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                if (arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                {
                    path = arg.Substring(name.Length + 1);
                }
                else if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                {
                    path = args[i + 1];
                }
            }

            path = path?.Trim('"');
            return !string.IsNullOrEmpty(path);
        }
    }
}
