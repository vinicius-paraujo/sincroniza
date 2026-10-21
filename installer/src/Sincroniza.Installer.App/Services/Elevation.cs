using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;

namespace Sincroniza.Installer.App.Services
{
    public static class Elevation
    {
        public const string FolderArgument = "--pasta";

        /// <summary>
        /// Restarts the installer as administrator for the same folder. Returns false if the user declines the UAC prompt.
        /// </summary>
        public static bool RestartAsAdministrator(string gameFolder)
        {
            var start = new ProcessStartInfo(Assembly.GetEntryAssembly().Location, $"{FolderArgument} \"{gameFolder}\"")
            {
                UseShellExecute = true,
                Verb = "runas"
            };

            try
            {
                Process.Start(start);
                return true;
            }
            catch (Win32Exception)
            {
                return false;
            }
        }
    }
}
