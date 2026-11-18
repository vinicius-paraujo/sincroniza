using System;
using Sincroniza.Debug.Core;
using UnityEngine.EventSystems;

namespace Sincroniza.Debug.Steps
{
    public sealed class MenuEventStep : IStep
    {
        private readonly string _event, _expected;
        private bool _sent;
        private string _selectionTrace;
        public MenuEventStep(string menuEvent, string expected) { _event = menuEvent; _expected = expected; }
        public string Description => $"native menu event {_event}, expect {_expected}";
        public void Start() { }
        public StepResult Poll()
        {
            var system = EventSystem.current;
            if (_event == "isolate")
            {
                if (system == null) return StepResult.Waiting("waiting for the event system");
                // This fixture supplies native events directly; automatic pointer/controller input must not compete.
                system.sendNavigationEvents = false;
                foreach (var module in system.GetComponents<BaseInputModule>()) module.enabled = false;
                return StepResult.Succeeded("automatic UI input disabled for the scenario");
            }
            var selected = system?.currentSelectedGameObject;
            if (selected == null) return StepResult.Waiting("waiting for native menu selection");
            if (!_sent)
            {
                if (!GameManager.instance.inputHandler.acceptingInput) return StepResult.Waiting("waiting for menu input before the event");
                var navigation = selected.GetComponent<UnityEngine.UI.Selectable>()?.navigation;
                _selectionTrace = $"from {selected.name}, down {navigation?.selectOnDown?.name}, up {navigation?.selectOnUp?.name}";
                if (_event == "submit") ExecuteEvents.Execute(selected, new BaseEventData(system), ExecuteEvents.submitHandler);
                else if (_event == "cancel") ExecuteEvents.Execute(selected, new BaseEventData(system), ExecuteEvents.cancelHandler);
                else ExecuteEvents.Execute(selected, new AxisEventData(system) { moveDir = (MoveDirection)Enum.Parse(typeof(MoveDirection), _event) }, ExecuteEvents.moveHandler);
                _selectionTrace += $", immediate {system.currentSelectedGameObject?.name}";
                _sent = true;
                return StepResult.Waiting("waiting for native selection after the event");
            }
            if (!GameManager.instance.inputHandler.acceptingInput) return StepResult.Waiting("waiting for menu transition");
            return selected.name == _expected ? StepResult.Succeeded(_selectionTrace)
                : StepResult.Failed($"selected {selected.name}, expected {_expected}; {_selectionTrace}; module {system.currentInputModule?.GetType().Name}");
        }
    }
}
