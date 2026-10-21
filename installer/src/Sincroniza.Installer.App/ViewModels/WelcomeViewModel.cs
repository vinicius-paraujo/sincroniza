using System;
using System.Collections.Generic;
using System.Windows.Input;
using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.ViewModels
{
    /// <summary>
    /// First contact shows nothing but the language choice, so nobody starts reading in a language they do not know.
    /// </summary>
    public sealed class WelcomeViewModel : ObservableObject
    {
        private Language _selected;

        public WelcomeViewModel(Action<Language> onContinue)
        {
            ContinueCommand = new RelayCommand(() => onContinue(_selected), () => _selected != null);
        }

        public IReadOnlyList<Language> Languages => Language.Supported;
        public ICommand ContinueCommand { get; }
        public bool HasChoice => _selected != null;

        public Language SelectedLanguage
        {
            get => _selected;
            set
            {
                if (Set(ref _selected, value))
                {
                    // The button text appears straight away in the chosen language.
                    Localizer.Current = value;
                    Raise(nameof(HasChoice));
                }
            }
        }
    }
}
