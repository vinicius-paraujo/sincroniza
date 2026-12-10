using System;
using System.Windows;
using Sincroniza.Installer.App.Services;
using Sincroniza.Installer.App.ViewModels;
using Sincroniza.Installer.App.Views;

namespace Sincroniza.Installer.App;

public partial class App : Application
{
    private void OnStartup(object sender, StartupEventArgs e)
    {
        var services = Core.InstallerServices.CreateDefault();
        _ = SelfRestart.CleanUpAsync(e.Args, services.SelfUpdate.Cleanup);
        var preference = Core.Localization.LanguagePreference.CreateDefault(services.Log);
        var main = new MainViewModel(services, preference, FolderArgument(e.Args), Shutdown);
        var window = new MainWindow { DataContext = main };
        main.LogRequested += () => new LogWindow(services.Log) { Owner = window }.ShowDialog();
        window.Show();
    }

    private static string FolderArgument(string[] args)
    {
        int index = Array.IndexOf(args, Elevation.FolderArgument);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
