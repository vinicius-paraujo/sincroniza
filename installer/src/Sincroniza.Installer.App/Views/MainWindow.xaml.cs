using System.Windows;
using Sincroniza.Installer.App.Services;

namespace Sincroniza.Installer.App.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += (_, __) => DarkTitleBar.Apply(this);
        }
    }
}
