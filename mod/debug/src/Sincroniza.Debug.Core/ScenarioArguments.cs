using System;
using System.Collections.Generic;

namespace Sincroniza.Debug.Core {
    /// <summary>
    /// Reads the scenario path from the game's command line. Without the argument the mod stays idle,
    /// so normal play is never affected.
    /// </summary>
    public static class ScenarioArguments {
        public const string Name = "--sincroniza-scenario";

        public static bool TryFind(IReadOnlyList<string> args, out string path) {
            path = null;
            for (var i = 0; i < args.Count; i++) {
                var arg = args[i];
                if (arg.StartsWith(Name + "=", StringComparison.OrdinalIgnoreCase)) {
                    path = arg.Substring(Name.Length + 1);
                } else if (string.Equals(arg, Name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count) {
                    path = args[i + 1];
                }
            }

            path = path?.Trim('"');
            return !string.IsNullOrEmpty(path);
        }
    }
}
