using Sincroniza.Installer.App.Mvvm;
using Sincroniza.Installer.Core.Domain;

namespace Sincroniza.Installer.App.ViewModels
{
    public enum RowStatus
    {
        Planned,
        Pending,
        Active,
        Done
    }

    public sealed class ActionRowViewModel : ObservableObject
    {
        private readonly PlannedAction _action;
        private RowStatus _status = RowStatus.Planned;

        public ActionRowViewModel(int number, PlannedAction action)
        {
            Number = number;
            _action = action;
        }

        public int Number { get; }
        public string Label => _action.Label.ToString();
        public string Detail => _action.Detail.ToString();

        public RowStatus Status
        {
            get => _status;
            set => Set(ref _status, value);
        }

        public void RefreshTexts() => RaiseAll();
    }
}
