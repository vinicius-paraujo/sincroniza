using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Logging
{
    /// <summary>
    /// Records everything the installer reads, downloads and changes, so the user can audit it.
    /// It stays in memory until the first change, because inspection must not write to disk.
    /// Entries keep their message, not its text: inspection runs before the player can pick a language.
    /// </summary>
    public sealed class InstallLog
    {
        public const string FileName = "Sincroniza.log";

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly object _lock = new object();
        private string _file;

        public string FilePath => _file;

        public void Read(string what, object detail) => Add("log.kind.read", what, detail);

        public void Download(string what, object detail) => Add("log.kind.download", what, detail);

        public void Write(string what, object detail) => Add("log.kind.write", what, detail);

        public void Error(string what, object detail) => Add("log.kind.error", what, detail);

        public string Text
        {
            get
            {
                lock (_lock)
                {
                    return string.Join(Environment.NewLine, _entries.Select(entry => entry.Render()));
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
                File.AppendAllLines(_file, _entries.Select(entry => entry.Render()), Encoding.UTF8);
            }
        }

        private void Add(string kindKey, string what, object detail)
        {
            var entry = new Entry(DateTime.Now, kindKey, what, detail);
            lock (_lock)
            {
                _entries.Add(entry);
                if (_file != null)
                {
                    File.AppendAllLines(_file, new[] { entry.Render() }, Encoding.UTF8);
                }
            }
        }

        private sealed class Entry
        {
            private readonly DateTime _time;
            private readonly string _kindKey;
            private readonly string _what;
            private readonly object _detail;

            public Entry(DateTime time, string kindKey, string what, object detail)
            {
                _time = time;
                _kindKey = kindKey;
                _what = what;
                _detail = detail;
            }

            public string Render() => $"{_time:HH:mm:ss} {Localizer.Get(_kindKey),-8} {_what} — {_detail}";
        }
    }
}
