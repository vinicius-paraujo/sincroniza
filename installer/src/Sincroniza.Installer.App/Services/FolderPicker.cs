using System.Windows.Forms;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.Services
{
    public static class FolderPicker
    {
        // WPF on .NET Framework has no folder dialog, so the Windows Forms one is used.
        public static string Pick(string initialFolder)
        {
            using (var dialog = new FolderBrowserDialog
                   {
                       Description = Localizer.Get("ui.folder.picker"),
                       ShowNewFolderButton = false,
                       SelectedPath = initialFolder ?? string.Empty
                   })
            {
                return dialog.ShowDialog() == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }
    }
}
