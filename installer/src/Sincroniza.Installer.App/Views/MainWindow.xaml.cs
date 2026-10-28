using System.Windows;

namespace Sincroniza.Installer.App.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
