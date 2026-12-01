using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Sincroniza.Core.Logging;

/// <summary>
/// Writes diagnostics to a file of its own per game session, inside the copy's installation. Every copy on a
/// machine shares the Modding API log, so a separate file keeps each player's record apart. Only the last
/// sessions are kept, so the folder never grows without bound. A session is written whole: a host change is
/// only understood from every line around it.
/// </summary>
public sealed class FileLog : ILog
{
    public const int KeptSessions = 10;
    private const string Extension = ".log";
    private const string StampFormat = "yyyy-MM-dd_HHmmss";

    private static readonly object Shared = new object();
    private static FileLog s_session;

    private readonly string _folder;
    private readonly string _stamp;
    private readonly Func<DateTime> _clock;
    private readonly object _gate = new object();
    private string _path;

    private FileLog(string folder, Func<DateTime> clock)
    {
        _folder = folder;
        _clock = clock;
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
            return s_session ?? (s_session = new FileLog(folder, clock ?? (() => DateTime.Now)));
        }
    }

    /// <summary>A log independent of the process session, for tests.</summary>
    public static FileLog Create(string folder, Func<DateTime> clock) => new FileLog(folder, clock);

    /// <summary>
    /// Adds the player's name to the file name once it is known, so the files of one machine are told apart.
    /// </summary>
    public void Label(string player)
    {
        string safe = new string((player ?? string.Empty).Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').Take(32).ToArray());
        if (safe.Length == 0) return;
        lock (_gate)
        {
            string target = Path.Combine(_folder, _stamp + "_" + safe + Extension);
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

    public void Debug(string message) => Write("DEBUG", message);
    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message) => Write("ERROR", message);

    private void Write(string level, string message)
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

        string line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} {1,-5} {2} {3}{4}",
            _clock(), level, string.IsNullOrEmpty(context) ? "-" : context, message, Environment.NewLine);

        lock (_gate)
        {
            try
            {
                File.AppendAllText(_path, line, Encoding.UTF8);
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
        foreach (string old in sessions.Skip(keep))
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
