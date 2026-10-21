using System;
using System.IO;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Platform
{
    public static class WriteAccess
    {
        /// <summary>
        /// Opens the file for writing without changing it, because inspection must not modify anything.
        /// </summary>
        public static bool CanWrite(string file)
        {
            try
            {
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                {
                    return true;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException)
            {
                // A file in use is a running-process problem, which is reported separately.
                return true;
            }
        }

        /// <summary>
        /// Symlinks could redirect writes outside the folders the installer is allowed to change.
        /// </summary>
        public static void RejectReparsePoint(string folder)
        {
            if (Directory.Exists(folder) && new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new InvalidOperationException(Localizer.Get("error.reparse", folder));
            }
        }
    }
}
