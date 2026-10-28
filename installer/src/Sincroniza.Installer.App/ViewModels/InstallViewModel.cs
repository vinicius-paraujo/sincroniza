using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.App.Services;
using Sincroniza.Installer.Core;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.ViewModels
{
    public sealed class InstallViewModel : ObservableObject, ILocalizedScreen
    {
        private readonly InstallerServices _services;
        private readonly Action<Diagnosis> _onAdvance;
        private readonly Action _onElevated;
        private readonly bool _detected;

        private string _path;
        private bool _reinstall;
        private Diagnosis _diagnosis;
        private Task<Diagnosis> _afterInstall;
        private InstallPhase _phase = InstallPhase.Setup;
        private int _percent;
        private bool _backup = true;
        private bool _confirmed;
        private string _errorKey;

        public InstallViewModel(InstallerServices services, Diagnosis diagnosis, bool detected,
            Action<Diagnosis> onAdvance, Action onElevated)
        {
            _services = services;
            _diagnosis = diagnosis;
            _detected = detected;
            _onAdvance = onAdvance;
            _onElevated = onElevated;
            _path = diagnosis.Facts.GameFolder;

            BrowseCommand = new RelayCommand(Browse, () => !IsLocked);
            PrimaryCommand = new RelayCommand(OnPrimary, () => Primary.IsEnabled);
            RebuildRows();
        }

        public ObservableCollection<ActionRowViewModel> Actions { get; } = new ObservableCollection<ActionRowViewModel>();
        public ICommand BrowseCommand { get; }
        public ICommand PrimaryCommand { get; }

        public string Path
        {
            get => _path;
            set
            {
                if (Set(ref _path, value))
                {
                    Diagnose();
                }
            }
        }

        public bool Backup
        {
            get => _backup;
            set { Set(ref _backup, value); RebuildRows(); }
        }

        public bool Confirmed
        {
            get => _confirmed;
            set { Set(ref _confirmed, value); RaiseAll(); }
        }

        public bool IsLocked => _phase != InstallPhase.Setup;
        public bool ShowFoundChip => _detected && _diagnosis.State != InstallState.E0NotFound;
        public bool ShowNotFoundChip => !_detected && _diagnosis.State == InstallState.E0NotFound;
        public string Situation => _phase == InstallPhase.Done ? Localizer.Get("ui.situation.done") : _diagnosis.Situation.ToString();
        public string Tone => _phase == InstallPhase.Done ? StatusTone.Ok : StatusTone.Of(_diagnosis);
        public IReadOnlyList<string> BlockSteps => _diagnosis.BlockSteps.Select(m => m.ToString()).ToList();
        public bool ShowBlock => _diagnosis.IsBlocked;
        public bool ShowActions => Actions.Count > 0;
        public bool ShowNothing => !_diagnosis.IsBlocked && Actions.Count == 0 && _diagnosis.State != InstallState.E0NotFound;
        public string ActionsTitle => Localizer.Get(_phase == InstallPhase.Done ? "ui.actions.done" : "ui.actions.planned");
        public bool ShowBackup => _diagnosis.HasOptionalBackup;
        public bool ShowConfirm => _diagnosis.RequiresConfirmation;
        public PrimaryButton Primary => PrimaryButton.For(_diagnosis, _phase, _percent, _confirmed);

        public string FooterNote
        {
            get
            {
                var key = _errorKey ?? (_phase == InstallPhase.Done ? "ui.footer.after" : null);
                return key == null ? null : Localizer.Get(key);
            }
        }

        public void RefreshTexts()
        {
            foreach (var row in Actions)
            {
                row.RefreshTexts();
            }

            RaiseAll();
        }

        private void Diagnose()
        {
            _diagnosis = _services.Diagnostician.Diagnose(_path, _reinstall);
            _errorKey = null;
            RebuildRows();
        }

        private void RebuildRows()
        {
            Actions.Clear();
            var selected = Core.Installation.Installer.Selected(_diagnosis, _backup);
            for (var i = 0; i < selected.Count; i++)
            {
                Actions.Add(new ActionRowViewModel(i + 1, selected[i]));
            }

            RaiseAll();
        }

        private void Browse()
        {
            var picked = FolderPicker.Pick(_path);
            if (picked != null)
            {
                Path = picked;
            }
        }

        private void OnPrimary()
        {
            switch (Primary.Intent)
            {
                case PrimaryIntent.Install:
                    Install();
                    break;
                case PrimaryIntent.Recheck:
                    Diagnose();
                    break;
                case PrimaryIntent.Reinstall:
                    _reinstall = true;
                    _diagnosis = _services.Diagnostician.Replan(_diagnosis, reinstall: true);
                    RebuildRows();
                    break;
                case PrimaryIntent.Elevate:
                    if (Elevation.RestartAsAdministrator(_path))
                    {
                        _onElevated();
                    }

                    break;
                case PrimaryIntent.Advance:
                    Advance();
                    break;
            }
        }

        private async void Advance() => _onAdvance(await _afterInstall);

        private async void Install()
        {
            SetPhase(InstallPhase.Installing);
            var rows = Actions.ToList();
            rows.ForEach(r => r.Status = RowStatus.Pending);
            try
            {
                await _services.Installer.RunAsync(_diagnosis, _backup, index =>
                    Application.Current.Dispatcher.Invoke(() => MarkStarted(rows, index)));
                rows.ForEach(r => r.Status = RowStatus.Done);
                _percent = 100;

                // Started while the user reads the summary, so the next button switches screens without waiting.
                _afterInstall = Task.Run(() => _services.Diagnostician.Diagnose(_path));
                SetPhase(InstallPhase.Done);
            }
            catch (Exception ex)
            {
                _errorKey = "ui.footer.failed";
                MessageBox.Show(ex.Message, "Sincroniza", MessageBoxButton.OK, MessageBoxImage.Error);
                SetPhase(InstallPhase.Setup);
                Diagnose();
            }
        }

        private void MarkStarted(IReadOnlyList<ActionRowViewModel> rows, int index)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].Status = i < index ? RowStatus.Done : i == index ? RowStatus.Active : RowStatus.Pending;
            }

            _percent = index * 100 / Math.Max(1, rows.Count);
            RaiseAll();
        }

        private void SetPhase(InstallPhase phase)
        {
            _phase = phase;
            RaiseAll();
        }
    }
}
