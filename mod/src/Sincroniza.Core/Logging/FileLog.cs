using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Sincroniza.Core.Logging {
    /// <summary>
    /// Writes diagnostics to a file inside the installation. Every game copy shares the Modding API log,
    /// so a file of its own keeps each copy's record when two copies run on the same machine.
    /// </summary>
    public sealed class FileLog : ILog {
        private static readonly Dictionary<string, FileLog> Instances =
            new Dictionary<string, FileLog>(StringComparer.OrdinalIgnoreCase);

        private readonly string _path;
        private readonly Func<DateTime> _clock;
        private readonly object _gate = new object();

        private FileLog(string path, Func<DateTime> clock) {
            _path = path;
            _clock = clock;
            // Each session starts a fresh file, so the record always matches the last run of this copy.
            File.WriteAllText(_path, string.Empty);
        }

        /// <summary>
        /// Returns the log for a path, creating it once per process. Client and server share the same file.
        /// </summary>
        public static FileLog For(string path, Func<DateTime> clock = null) {
            lock (Instances) {
                if (!Instances.TryGetValue(path, out var log)) {
                    log = new FileLog(path, clock ?? (() => DateTime.Now));
                    Instances[path] = log;
                }

                return log;
            }
        }

        public void Debug(string message) => Write("DEBUG", message);
        public void Info(string message) => Write("INFO", message);
        public void Warn(string message) => Write("WARN", message);
        public void Error(string message) => Write("ERROR", message);

        private void Write(string level, string message) {
            var line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} [{1}] {2}{3}",
                _clock(), level, message, Environment.NewLine);

            lock (_gate) {
                try {
                    File.AppendAllText(_path, line);
                } catch (IOException) {
                    // Diagnostics must never break the game; the shared log still receives the message.
                }
            }
        }
    }
}
