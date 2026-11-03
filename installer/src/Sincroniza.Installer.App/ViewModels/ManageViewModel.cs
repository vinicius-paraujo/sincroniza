using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.Core;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Settings;

namespace Sincroniza.Installer.App.ViewModels
{
    public sealed class ManageViewModel : ObservableObject, ILocalizedScreen
    {
        private readonly InstallerServices _services;
        private readonly InstallationFacts _facts;
        private HkmpOptions _saved;
        private readonly HkmpOptions _current;
        private bool _savedSkinsEnabled;
        private bool _skinsEnabled;
        private bool _justSaved;

        public ManageViewModel(InstallerServices services, InstallationFacts facts, Action onReinstall)
        {
            _services = services;
            _facts = facts;
            _saved = services.Settings.Read();
            _current = _saved.Copy();
            _savedSkinsEnabled = _skinsEnabled = services.ModSettings.ReadSkinsEnabled();

            SaveCommand = new RelayCommand(Save, () => IsDirty);
            ReinstallCommand = new RelayCommand(onReinstall);
            LaunchCommand = new RelayCommand(Launch);
        }

        public ICommand SaveCommand { get; }
        public ICommand ReinstallCommand { get; }
        public ICommand LaunchCommand { get; }

        public string GameFolder => _facts.GameFolder;
        public string GameVersion => _facts.GameVersion;
        public string ApiVersion => _facts.ApiVersion?.ToString();
        public string HkmpVersion => _facts.HkmpVersion;
        public string Title => Localizer.Get("ui.manage.title", _facts.ModVersion);

        public bool FullSynchronisation
        {
            get => _current.FullSynchronisation;
            set { _current.FullSynchronisation = value; Changed(); }
        }

        public bool DisplayPing
        {
            get => _current.DisplayPing;
            set { _current.DisplayPing = value; Changed(); }
        }

        public bool IsPvpEnabled
        {
            get => _current.IsPvpEnabled;
            set { _current.IsPvpEnabled = value; Changed(); }
        }

        public bool SkinsEnabled
        {
            get => _skinsEnabled;
            set { _skinsEnabled = value; Changed(); }
        }

        public bool ShowSyncWarning => !_current.FullSynchronisation;
        public bool IsDirty => !_current.SameAs(_saved) || _skinsEnabled != _savedSkinsEnabled;
        public bool ShowSave => IsDirty || _justSaved;
        public string SaveLabel => Localizer.Get(_justSaved && !IsDirty ? "ui.button.saved" : "ui.button.save");

        public void RefreshTexts() => RaiseAll();

        private void Changed()
        {
            _justSaved = false;
            RaiseAll();
        }

        private bool GameIsRunning() =>
            _services.Processes.IsRunning("hollow_knight") || _services.Processes.IsRunning("Hollow Knight");

        private void Launch()
        {
            if (GameIsRunning())
            {
                MessageBox.Show(Localizer.Get("ui.launch.running"), "Sincroniza", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var launch = GameLaunch.For(_facts.GameFolder);
            try
            {
                Process.Start(new ProcessStartInfo(launch.Target) { UseShellExecute = true, WorkingDirectory = launch.WorkingDirectory });
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localizer.Get("ui.launch.failed", ex.Message), "Sincroniza", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Save()
        {
            // HKMP rewrites its settings when the game closes, which would discard this change.
            if (GameIsRunning())
            {
                MessageBox.Show(Localizer.Get("ui.manage.close.game"), "Sincroniza",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_services.Log.FilePath == null)
            {
                _services.Log.PersistTo(_facts.GameFolder);
            }

            var transaction = new Transaction(Path.Combine(_facts.GameFolder, "Sincroniza-transacao"), _services.Log);
            _services.Settings.Write(_current, transaction);
            if (_skinsEnabled != _savedSkinsEnabled)
            {
                _services.ModSettings.WriteSkinsEnabled(_skinsEnabled, transaction);
            }

            transaction.Commit();

            _saved = _current.Copy();
            _savedSkinsEnabled = _skinsEnabled;
            _justSaved = true;
            RaiseAll();
        }
    }
}
