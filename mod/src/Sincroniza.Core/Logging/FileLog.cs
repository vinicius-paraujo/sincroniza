using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Sincroniza.Core.Logging
{
    /// <summary>
    /// Writes diagnostics to a file of its own per game session, inside the copy's installation. Every copy on a
    /// machine shares the Modding API log, so a separate file keeps each player's record apart. Only the last
    /// sessions are kept, and each file has a size limit, so the folder never grows without bound.
    /// </summary>
    public sealed class FileLog : ILog
    {
        public const int KeptSessions = 10;
        public const long MaxBytes = 5L * 1024 * 1024;
        private const string Extension = ".log";
        private const string StampFormat = "yyyy-MM-dd_HHmmss";

        private static readonly object Shared = new object();
        private static FileLog _session;

        private readonly string _folder;
        private readonly string _stamp;
        private readonly Func<DateTime> _clock;
        private readonly long _maxBytes;
        private readonly object _gate = new object();
        private string _path;
        private long _written;
        private bool _capped;

        private FileLog(string folder, Func<DateTime> clock, long maxBytes)
        {
            _folder = folder;
            _clock = clock;
            _maxBytes = maxBytes;
            _stamp = clock().ToString(StampFormat, CultureInfo.InvariantCulture);
            Directory.CreateDirectory(folder);
            _path = Path.Combine(folder, _stamp + Extension);
            File.WriteAllText(_path, string.Empty);
            Prune(folder, KeptSessions);
        }

        /// <summary>The file of the current session.</summary>
        public string CurrentPath => _path;

        /// <summary>
        /// Where the line happens: room and whether this copy hosts it. Lines written before the game knows
        /// the room show a dash.
        /// </summary>
        public Func<string> Context { get; set; }

        /// <summary>
        /// Returns this process's session log, creating it once. Client, server and HKMP write to the same file.
        /// </summary>
        public static FileLog Session(string folder, Func<DateTime> clock = null)
        {
            lock (Shared)
            {
                return _session ?? (_session = new FileLog(folder, clock ?? (() => DateTime.Now), MaxBytes));
            }
        }

        /// <summary>A log independent of the process session, for tests.</summary>
        public static FileLog Create(string folder, Func<DateTime> clock, long maxBytes = MaxBytes) =>
            new FileLog(folder, clock, maxBytes);

        /// <summary>
        /// Adds the player's name to the file name once it is known, so the files of one machine are told apart.
        /// </summary>
        public void Label(string player)
        {
            var safe = new string((player ?? string.Empty).Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').Take(32).ToArray());
            if (safe.Length == 0) return;
            lock (_gate)
            {
                var target = Path.Combine(_folder, _stamp + "_" + safe + Extension);
                if (target == _path) return;
                try
                {
                    File.Move(_path, target);
                    _path = target;
                }
                catch (IOException)
                {
                    // A name that cannot be applied keeps the session in its first file.
                }
            }
        }

        public void Debug(string message) => Write("DEBUG", message, important: false);
        public void Info(string message) => Write("INFO", message, important: false);
        public void Warn(string message) => Write("WARN", message, important: true);
        public void Error(string message) => Write("ERROR", message, important: true);

        private void Write(string level, string message, bool important)
        {
            string context;
            try
            {
                context = Context?.Invoke();
            }
            catch (Exception)
            {
                context = null;
            }

            var line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} {1,-5} {2} {3}{4}",
                _clock(), level, string.IsNullOrEmpty(context) ? "-" : context, message, Environment.NewLine);

            lock (_gate)
            {
                // Past the limit only warnings and errors are kept: they are rare and the reason to open the file.
                if (_written + line.Length > _maxBytes && !important)
                {
                    if (_capped) return;
                    _capped = true;
                    line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} WARN  - Size limit reached; only warnings and errors from now on.{1}",
                        _clock(), Environment.NewLine);
                }

                try
                {
                    File.AppendAllText(_path, line, Encoding.UTF8);
                    _written += line.Length;
                }
                catch (IOException)
                {
                    // Diagnostics must never break the game.
                }
            }
        }

        // Session files sort by their timestamp prefix; the oldest go first.
        private static void Prune(string folder, int keep)
        {
            var sessions = Directory.GetFiles(folder, "*" + Extension).OrderByDescending(Path.GetFileName, StringComparer.Ordinal).ToList();
            foreach (var old in sessions.Skip(keep))
            {
                try
                {
                    File.Delete(old);
                }
                catch (IOException)
                {
                    // Another copy may still be writing an old session; it goes in a later start.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
