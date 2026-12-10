using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.Core;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.ViewModels;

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

        string folder = folderArgument ?? services.Steam.FindGame();
        _detected = folderArgument == null && folder != null;

        // Hashing the Modding API takes a moment; doing it while the welcome screen is read hides that wait.
        _initialDiagnosis = Task.Run(() => services.Diagnostician.Diagnose(folder));

        Update = new UpdateViewModel(services, CurrentGameFolder, () => (Screen as InstallViewModel)?.IsLocked == true, shutdown);
        Update.Start();

        Language saved = preference.Load();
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

    /// <summary>The welcome screen does not show it: the language comes first.</summary>
    public UpdateViewModel Update { get; }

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
        }
    }

    private async void ContinueFromWelcome()
    {
        _preference.Save(Localizer.Current);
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
        // The check after installing can be cut short, for example by an open game, and then proves nothing.
        Screen = new InstallViewModel(_services, diagnosis, _detected, ShowFor, _shutdown);
    }

    private void ShowManage(Diagnosis diagnosis)
    {
        Screen = new ManageViewModel(_services, diagnosis.Facts,
            () => ShowInstall(_services.Diagnostician.Replan(diagnosis, reinstall: true)));
    }

    private string CurrentGameFolder() =>
        (Screen as ManageViewModel)?.GameFolder ?? (Screen as InstallViewModel)?.Path;

    private void OnLanguageChanged()
    {
        (Screen as ILocalizedScreen)?.RefreshTexts();
        Update.RefreshTexts();
        Raise(nameof(CurrentLanguage));
    }
}
