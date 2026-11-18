using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Sincroniza.Core.Diagnostics
{
    /// <summary>Writes completed captures atomically and retains a bounded collection of recorder files only.</summary>
    public sealed class FlightStore
    {
        private readonly string _root;
        private readonly int _files;
        private readonly long _bytes;
        public FlightStore(string root, int files = 32, long bytes = 128 * 1024 * 1024)
        {
            if (files <= 0 || bytes <= 0) throw new ArgumentOutOfRangeException(nameof(files));
            _root = root; _files = files; _bytes = bytes;
        }
        public string Write(string session, string incident, string copy, string header, IReadOnlyList<string> frames)
        {
            // Only generated IDs form paths; scene names, log messages and player names never do.
            if (!Guid.TryParseExact(session, "N", out _) || !Guid.TryParseExact(incident, "N", out _) || !Guid.TryParseExact(copy, "N", out _))
                throw new ArgumentException("Invalid recorder ID.");
            var directory = Path.Combine(_root, session); Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, incident + "-" + copy + ".flight.jsonl");
            var temporary = path + ".tmp";
            try
            {
                using (var writer = new StreamWriter(temporary, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine(header);
                    foreach (var frame in frames) writer.WriteLine(frame);
                }
                if (new FileInfo(temporary).Length > _bytes) throw new IOException("Capture exceeds disk budget.");
                if (File.Exists(path)) { File.Delete(temporary); return path; }
                File.Move(temporary, path);
                var files = new DirectoryInfo(_root).GetFiles("*.flight.jsonl", SearchOption.AllDirectories)
                    .OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.FullName).ToArray();
                long total = 0;
                for (var i = 0; i < files.Length; i++)
                {
                    total += files[i].Length;
                    if (i >= _files || total > _bytes) files[i].Delete();
                }
                return path;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
