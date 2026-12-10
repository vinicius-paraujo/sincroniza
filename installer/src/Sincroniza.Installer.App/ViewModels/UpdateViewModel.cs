using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.App.Services;
using Sincroniza.Installer.Core;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Updates;

namespace Sincroniza.Installer.App.ViewModels;

public enum UpdateState
{
    Checking,

    /// <summary>Nothing to show: up to date, no answer from GitHub, or the player chose "Not now".</summary>
    Hidden,
    Available,
    Updating,
    Failed,

    /// <summary>A new version exists, but the installer's folder cannot be changed.</summary>
    Protected
}

/// <summary>
/// The installer's own update, shared by the install and manage screens so its card survives switching between them.
/// It checks once per opening; nothing is downloaded before the player presses Update.
/// </summary>
public sealed class UpdateViewModel : ObservableObject
{
    private readonly InstallerServices.SelfUpdateServices _update;
    private readonly InstallerServices _services;
    private readonly Func<string> _gameFolder;
    private readonly Func<bool> _screenIsBusy;
    private readonly Action _shutdown;

    private UpdateState _state = UpdateState.Hidden;
    private AvailableRelease _release;
    private double _progress;

    /// <param name="gameFolder">The game folder the screen is showing, where the log is kept.</param>
    /// <param name="screenIsBusy">True while the screen is installing, when the installer must not replace itself.</param>
    public UpdateViewModel(InstallerServices services, Func<string> gameFolder, Func<bool> screenIsBusy, Action shutdown)
    {
        _services = services;
        _update = services.SelfUpdate;
        _gameFolder = gameFolder;
        _screenIsBusy = screenIsBusy;
        _shutdown = shutdown;

        ApplyCommand = new RelayCommand(Apply, CanApply);
        LaterCommand = new RelayCommand(() => State = UpdateState.Hidden);
        NotesCommand = new RelayCommand(OpenReleasePage);
    }

    public ICommand ApplyCommand { get; }
    public ICommand LaterCommand { get; }

    /// <summary>Opens the release on GitHub, both for its notes and for a manual download.</summary>
    public ICommand NotesCommand { get; }

    public UpdateState State
    {
        get => _state;
        private set
        {
            if (Set(ref _state, value))
            {
                RaiseAll();

                // The state changes when the check or the download ends, with no input event to re-query the buttons.
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsChecking => _state == UpdateState.Checking;
    public bool IsBusy => _state == UpdateState.Updating;
    public bool ShowNotice => _state != UpdateState.Hidden && _state != UpdateState.Checking;
    public bool IsWarning => _state == UpdateState.Failed || _state == UpdateState.Protected;
    public bool ShowDot => _state == UpdateState.Available || _state == UpdateState.Updating;
    public bool ShowNotesLink => _state == UpdateState.Available;
    public bool ShowChoice => _state == UpdateState.Available || _state == UpdateState.Failed || _state == UpdateState.Protected;
    public bool ShowProgress => _state == UpdateState.Updating;
    public double Progress => _progress;
    public string Percent => $"{(int)(_progress * 100)}%";

    public string Text
    {
        get
        {
            string version = _release?.Version.ToString();
            switch (_state)
            {
                case UpdateState.Available: return Localizer.Get("ui.update.available", version);
                case UpdateState.Updating: return Localizer.Get("ui.update.progress", version);
                case UpdateState.Failed: return Localizer.Get("ui.update.failed");
                case UpdateState.Protected: return Localizer.Get("ui.update.readonly", version);
                default: return null;
            }
        }
    }

    public string ChoiceLabel => Localizer.Get(_state == UpdateState.Failed ? "ui.update.retry"
        : _state == UpdateState.Protected ? "ui.update.download" : "ui.update.apply");

    public ICommand ChoiceCommand => _state == UpdateState.Protected ? NotesCommand : ApplyCommand;

    public void RefreshTexts() => RaiseAll();

    /// <summary>Runs the check in the background; an installer whose own version is unknown does not check.</summary>
    public async void Start()
    {
        if (_update.InstallerVersion == null)
        {
            return;
        }

        State = UpdateState.Checking;
        UpdateCheckResult result = await _update.Check.RunAsync(_update.InstallerVersion);
        if (result.Outcome != UpdateCheckOutcome.NewVersion)
        {
            State = UpdateState.Hidden;
            return;
        }

        _release = result.Release;
        State = _update.Replacement.CanReplace(SelfRestart.InstallerFolder) ? UpdateState.Available : UpdateState.Protected;
    }

    private async void Apply()
    {
        // A second press before the card redraws must not start a second download and replacement.
        if (!CanApply())
        {
            return;
        }

        State = UpdateState.Updating;
        SetProgress(0);
        KeepLog();
        string work = Path.Combine(Path.GetTempPath(), "Sincroniza-atualizacao-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string staging = await _update.Package.PrepareAsync(_release, work, new Progress<double>(SetProgress));
            _update.Replacement.Replace(staging, SelfRestart.InstallerFolder);
        }
        catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException
                                   || ex is InvalidOperationException)
        {
            _services.Log.Error(_release.PageUrl, new Message("log.update.failed", ex.Message));
            State = UpdateState.Failed;
            return;
        }
        finally
        {
            DeleteQuietly(work);
        }

        _services.Log.Write(SelfRestart.InstallerFolder, new Message("log.update.restart"));
        if (!SelfRestart.StartNewInstaller(_gameFolder()))
        {
            // The files are already the new version, so the next opening is the new installer.
            MessageBox.Show(Localizer.Get("ui.update.reopen"), "Sincroniza", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        _shutdown();
    }

    private bool CanApply() =>
        (_state == UpdateState.Available || _state == UpdateState.Failed) && !_screenIsBusy();

    private void SetProgress(double value)
    {
        _progress = value;
        Raise(nameof(Progress));
        Raise(nameof(Percent));
    }

    // The log only becomes a file once something changes; an update is such a change, and the game folder is
    // where the player already finds the log of every installation.
    private void KeepLog()
    {
        string folder = _gameFolder();
        if (_services.Log.FilePath != null || folder == null || !Directory.Exists(folder))
        {
            return;
        }

        try
        {
            _services.Log.PersistTo(folder);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // The log stays in memory and still opens from the Logs button; it is no reason to stop the update.
        }
    }

    private void OpenReleasePage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_release.PageUrl) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            _services.Log.Error(_release.PageUrl, new Message("log.update.noBrowser", ex.Message));
        }
    }

    private static void DeleteQuietly(string folder)
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // A leftover in the temporary folder is harmless; Windows clears it.
        }
    }
}
