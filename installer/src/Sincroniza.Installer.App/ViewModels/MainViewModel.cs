using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.Core;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.ViewModels
{
    /// <summary>
    /// Decides which screen is shown; each screen view model owns its own flow.
    /// Screens receive an existing diagnosis, so switching between them never reads the disk again.
    /// </summary>
    public sealed class MainViewModel : ObservableObject
    {
        private readonly InstallerServices _services;
        private readonly LanguagePreference _preference;
        private readonly Action _shutdown;
        private readonly bool _detected;
        private readonly Task<Diagnosis> _initialDiagnosis;
        private object _screen;

        public MainViewModel(InstallerServices services, LanguagePreference preference, string folderArgument, Action shutdown)
        {
            _services = services;
            _preference = preference;
            _shutdown = shutdown;
            ShowLogCommand = new RelayCommand(() => LogRequested?.Invoke());
            Localizer.Changed += OnLanguageChanged;

            var folder = folderArgument ?? services.Steam.FindGame();
            _detected = folderArgument == null && folder != null;

            // Hashing the Modding API takes a moment; doing it while the user picks a language hides that wait.
            _initialDiagnosis = Task.Run(() => services.Diagnostician.Diagnose(folder));

            var saved = preference.Load();
            if (saved == null)
            {
                Localizer.Current = Language.FromCulture(CultureInfo.CurrentUICulture);
                Screen = new WelcomeViewModel(ContinueFromWelcome);
            }
            else
            {
                Localizer.Current = saved;
                ShowFor(_initialDiagnosis.Result);
            }
        }

        public event Action LogRequested;

        public ICommand ShowLogCommand { get; }
        public IReadOnlyList<Language> Languages => Language.Supported;
        public bool ShowHeader => !(Screen is WelcomeViewModel);

        public Language CurrentLanguage
        {
            get => Localizer.Current;
            set
            {
                if (value != null && value != Localizer.Current)
                {
                    Localizer.Current = value;
                    _preference.Save(value);
                }
            }
        }

        public object Screen
        {
            get => _screen;
            private set
            {
                Set(ref _screen, value);
                Raise(nameof(ShowHeader));
            }
        }

        private async void ContinueFromWelcome(Language language)
        {
            _preference.Save(language);
            ShowFor(await _initialDiagnosis);
        }

        private void ShowFor(Diagnosis diagnosis)
        {
            if (diagnosis.IsInstalled)
            {
                ShowManage(diagnosis);
            }
            else
            {
                ShowInstall(diagnosis);
            }
        }

        private void ShowInstall(Diagnosis diagnosis)
        {
            Screen = new InstallViewModel(_services, diagnosis, _detected, ShowManage, _shutdown);
        }

        private void ShowManage(Diagnosis diagnosis)
        {
            Screen = new ManageViewModel(_services, diagnosis.Facts,
                () => ShowInstall(_services.Diagnostician.Replan(diagnosis, reinstall: true)));
        }

        private void OnLanguageChanged()
        {
            (Screen as ILocalizedScreen)?.RefreshTexts();
            Raise(nameof(CurrentLanguage));
        }
    }
}
