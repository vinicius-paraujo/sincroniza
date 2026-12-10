using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// Puts the files of a verified release in place of the installer's own. Windows lets a running program and its
/// libraries be renamed but not deleted, so each current file is set aside with a suffix, and the new installer
/// removes those on its next start.
/// </summary>
public sealed class SelfReplacement
{
    public const string LeftoverSuffix = ".old";

    // Files every package ships and the installer never holds open, so opening one for writing tests the folder
    // without changing anything.
    private static readonly string[] WriteProbes = { "Sincroniza.exe.config", "README.txt" };

    private readonly InstallLog _log;
    private readonly string _temporaryRoot;

    public SelfReplacement(InstallLog log) : this(log, Path.GetTempPath()) { }

    /// <param name="temporaryRoot">The system's temporary folder, where an installer opened from inside the zip runs.</param>
    public SelfReplacement(InstallLog log, string temporaryRoot)
    {
        _log = log;
        _temporaryRoot = Path.GetFullPath(temporaryRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    /// <summary>
    /// False when the folder cannot be written, and also inside the temporary folder: Explorer runs an installer
    /// opened from a zip there, and replacing that copy would be lost when Explorer cleans up.
    /// </summary>
    public bool CanReplace(string installerFolder)
    {
        string folder = Path.GetFullPath(installerFolder);
        if ((folder + Path.DirectorySeparatorChar).StartsWith(_temporaryRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string probe = WriteProbes.Select(name => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
        return probe != null && WriteAccess.CanWrite(probe);
    }

    /// <summary>Moves every file of the staging folder into the installer folder, undoing all moves on any failure.</summary>
    public void Replace(string stagingFolder, string installerFolder)
    {
        WriteAccess.RejectReparsePoint(installerFolder);
        string staging = Path.GetFullPath(stagingFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var moves = new List<Move>();
        try
        {
            foreach (string staged in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(installerFolder, staged.Substring(staging.Length));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                var move = new Move(target, File.Exists(target) ? target + LeftoverSuffix : null);
                if (move.Leftover != null)
                {
                    File.Delete(move.Leftover);
                    File.Move(target, move.Leftover);
                }

                // Recorded before the new file arrives, so a failure right here still restores the old one.
                moves.Add(move);
                File.Move(staged, target);
                _log.Write(target, new Message("log.update.replaced"));
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            _log.Error(installerFolder, new Message("log.update.rollback", ex.Message));
            Undo(moves);
            throw;
        }
    }

    private void Undo(List<Move> moves)
    {
        for (int i = moves.Count - 1; i >= 0; i--)
        {
            Move move = moves[i];
            try
            {
                // The old file was set aside first, so whatever sits at the target now is the new one.
                if (File.Exists(move.Target))
                {
                    File.Delete(move.Target);
                }

                if (move.Leftover != null)
                {
                    File.Move(move.Leftover, move.Target);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _log.Error(move.Target, new Message("log.update.restoreFailed", ex.Message));
            }
        }
    }

    private sealed class Move
    {
        public Move(string target, string leftover)
        {
            Target = target;
            Leftover = leftover;
        }

        public string Target { get; }

        /// <summary>Where the previous file was set aside, or null when the file is new.</summary>
        public string Leftover { get; }
    }
}
