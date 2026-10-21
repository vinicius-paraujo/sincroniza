using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Sincroniza.Installer.Core.Platform
{
    public static class KnownFolders
    {
        private static readonly Guid LocalLowId = new Guid("A520A1A4-1780-4FF6-BD18-167343C5AF16");

        /// <summary>
        /// Unity stores per-user game data in LocalLow, which has no Environment.SpecialFolder value.
        /// </summary>
        public static string LocalLow()
        {
            if (SHGetKnownFolderPath(LocalLowId, 0, IntPtr.Zero, out var pointer) == 0)
            {
                var path = Marshal.PtrToStringUni(pointer);
                Marshal.FreeCoTaskMem(pointer);
                return path;
            }

            return Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? string.Empty, "AppData", "LocalLow");
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags,
            IntPtr token, out IntPtr path);
    }
}
