using System.Windows;
using Sincroniza.Installer.App.Services;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;

namespace Sincroniza.Installer.App.Views
{
    public partial class LogWindow : Window
    {
        public LogWindow(InstallLog log)
        {
            InitializeComponent();
            SourceInitialized += (_, __) => DarkTitleBar.Apply(this);
            Location.Text = log.FilePath == null
                ? Localizer.Get("ui.log.memory")
                : Localizer.Get("ui.log.saved", log.FilePath);
            Lines.Text = log.Text;
        }
    }
}
