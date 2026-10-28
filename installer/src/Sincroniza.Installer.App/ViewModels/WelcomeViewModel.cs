using System;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;

namespace Sincroniza.Installer.App.ViewModels
{
    /// <summary>
    /// First contact presents the project; the language is already set from the system and can be changed in the title bar.
    /// </summary>
    public sealed class WelcomeViewModel : ObservableObject
    {
        public WelcomeViewModel(Action onContinue)
        {
            ContinueCommand = new RelayCommand(onContinue);
        }

        public ICommand ContinueCommand { get; }
    }
}
