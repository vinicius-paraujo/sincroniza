using System;
using System.IO;
using System.Reflection;
using System.Text;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Copies everything the mods log, Sincroniza and HKMP included, into a file of this copy's own. Two copies of the
    /// game on one computer share the mod log: the second to start truncates it, and both then write into it, so one
    /// copy's record of a failure is lost under the other's. The shared log keeps receiving everything as before.
    /// </summary>
    public sealed class TraceModLogStep : IStep
    {
        private static string _file;
        private readonly string _folder;

        public TraceModLogStep(string folder) { _folder = folder; }
        public string Description => "copy the mod log to this copy's folder";

        public void Start()
        {
            Directory.CreateDirectory(_folder);
            var path = Path.Combine(_folder, "modlog.txt");
            if (_file == path) return;
            _file = path;
            var logger = typeof(Modding.Logger);
            var writerField = logger.GetField("Writer", BindingFlags.Static | BindingFlags.NonPublic);
            var lockField = logger.GetField("Locker", BindingFlags.Static | BindingFlags.NonPublic);
            if (writerField == null || lockField == null) return;
            // Each line gets the time, so this copy's log can be laid beside the room and entity traces.
            logger.GetField("_includeTimestamps", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, true);
            lock (lockField.GetValue(null))
            {
                var current = writerField.GetValue(null) as StreamWriter;
                // Wrapping a writer installed by an earlier run of this step would copy into the old file too.
                var shared = current?.BaseStream is Tee tee ? tee.Shared : current?.BaseStream;
                var own = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                writerField.SetValue(null, new StreamWriter(new Tee(shared, own), Encoding.UTF8) { AutoFlush = true });
            }
        }

        public StepResult Poll() => StepResult.Succeeded("copying the mod log to " + _file);

        // Writes every byte to the shared log and to this copy's file.
        private sealed class Tee : Stream
        {
            private readonly Stream _own;

            public Tee(Stream shared, Stream own) { Shared = shared; _own = own; }

            public Stream Shared { get; }

            public override void Write(byte[] buffer, int offset, int count)
            {
                try { Shared?.Write(buffer, offset, count); } catch (Exception) { }
                try { _own.Write(buffer, offset, count); } catch (Exception) { }
            }

            public override void Flush()
            {
                try { Shared?.Flush(); } catch (Exception) { }
                try { _own.Flush(); } catch (Exception) { }
            }

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => _own.Length;
            public override long Position { get => _own.Position; set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }
    }
}
