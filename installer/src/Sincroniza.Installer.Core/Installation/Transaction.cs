using System;
using System.Collections.Generic;
using System.IO;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation
{
    /// <summary>
    /// A half-installed Modding API leaves the game unable to start, so every touched file can be put back.
    /// </summary>
    public sealed class Transaction
    {
        private readonly string _folder;
        private readonly InstallLog _log;
        private readonly List<(string Path, string Copy)> _entries = new List<(string, string)>();
        private readonly HashSet<string> _tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Transaction(string folder, InstallLog log)
        {
            _folder = folder;
            _log = log;
        }

        /// <summary>Must be called before the file is created or replaced.</summary>
        public void Track(string path)
        {
            if (!_tracked.Add(path))
            {
                return;
            }

            string copy = null;
            if (File.Exists(path))
            {
                Directory.CreateDirectory(_folder);
                copy = Path.Combine(_folder, $"{_entries.Count:D3}-{Path.GetFileName(path)}");
                File.Copy(path, copy, true);
            }

            _entries.Add((path, copy));
        }

        public void Commit() => DeleteFolder();

        public void Rollback()
        {
            var restored = true;
            for (var i = _entries.Count - 1; i >= 0; i--)
            {
                restored &= Restore(_entries[i].Path, _entries[i].Copy);
            }

            // A file that could not be put back still has its only original copy in the folder.
            if (restored)
            {
                DeleteFolder();
            }
            else
            {
                _log.Error(_folder, new Message("log.rollback.kept"));
            }
        }

        private bool Restore(string path, string copy)
        {
            try
            {
                if (copy != null)
                {
                    File.Copy(copy, path, true);
                    _log.Write(path, new Message("log.rollback.restored"));
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                    _log.Write(path, new Message("log.rollback.removed"));
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _log.Error(path, new Message("log.rollback.failed", ex.Message));
                return false;
            }
        }

        private void DeleteFolder()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }
    }
}
