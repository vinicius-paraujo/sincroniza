using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Logging
{
    /// <summary>
    /// Records everything the installer reads, downloads and changes, so the user can audit it.
    /// It stays in memory until the first change, because inspection must not write to disk.
    /// </summary>
    public sealed class InstallLog
    {
        public const string FileName = "Sincroniza.log";

        private readonly List<string> _lines = new List<string>();
        private readonly object _lock = new object();
        private string _file;

        public string FilePath => _file;

        public void Read(string what, string detail) => Add("log.kind.read", what, detail);

        public void Download(string what, string detail) => Add("log.kind.download", what, detail);

        public void Write(string what, string detail) => Add("log.kind.write", what, detail);

        public void Error(string what, string detail) => Add("log.kind.error", what, detail);

        public string Text
        {
            get
            {
                lock (_lock)
                {
                    return string.Join(Environment.NewLine, _lines);
                }
            }
        }

        public void PersistTo(string gameFolder)
        {
            lock (_lock)
            {
                _file = Path.Combine(gameFolder, FileName);
                var header = $"===== Sincroniza · {DateTime.Now:yyyy-MM-dd HH:mm:ss} =====";
                File.AppendAllLines(_file, new[] { header }, Encoding.UTF8);
                File.AppendAllLines(_file, _lines, Encoding.UTF8);
            }
        }

        private void Add(string kindKey, string what, string detail)
        {
            var line = $"{DateTime.Now:HH:mm:ss} {Localizer.Get(kindKey),-8} {what} — {detail}";
            lock (_lock)
            {
                _lines.Add(line);
                if (_file != null)
                {
                    File.AppendAllLines(_file, new[] { line }, Encoding.UTF8);
                }
            }
        }
    }
}
