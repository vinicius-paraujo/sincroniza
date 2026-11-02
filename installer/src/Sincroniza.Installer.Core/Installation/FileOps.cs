using Sincroniza.Installer.Core.Localization;
using System.IO;

namespace Sincroniza.Installer.Core.Installation
{
    internal static class FileOps
    {
        public static void CopyTracked(string source, string destination, InstallContext context, Message reason)
        {
            context.Transaction.Track(destination);
            File.Copy(source, destination, true);
            context.Log.Write(destination, reason);
        }

        public static void CopyFolder(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }

            foreach (var folder in Directory.GetDirectories(source))
            {
                CopyFolder(folder, Path.Combine(destination, Path.GetFileName(folder)));
            }
        }
    }
}
