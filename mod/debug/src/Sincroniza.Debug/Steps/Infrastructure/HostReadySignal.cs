using System;
using System.IO;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// A file both test copies on the machine can see, written when the host is in the room with its server
    /// running. Connection attempts made before the server starts leave the joining copy stuck, so it waits
    /// for this file instead of retrying blindly.
    /// </summary>
    public static class HostReadySignal
    {
        private static readonly string FilePath = Path.Combine(Path.GetTempPath(), "sincroniza-debug-host-ready");

        public static void Clear()
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }

        public static void Raise() => File.WriteAllText(FilePath, DateTime.UtcNow.ToString("O"));

        /// <summary>Whether a host became ready at or after the given moment, so an old file is ignored.</summary>
        public static bool RaisedSince(DateTime utc) => File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) >= utc;
    }
}
