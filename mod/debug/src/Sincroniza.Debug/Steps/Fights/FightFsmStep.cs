using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class FightFsmStep : IStep
    {
        private readonly string _object;
        private readonly string _fsm;
        private readonly string _event;
        private readonly string _state;

        public FightFsmStep(string obj, string fsm, string evt, string state)
        {
            _object = obj; _fsm = fsm; _event = evt; _state = state;
        }

        public string Description => $"drive {_object} / {_fsm}: {_event ?? _state}";
        public void Start() { }

        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            // HKMP keeps an inactive copy of synchronised objects; the active one is the machine that runs.
            var fsm = Object.FindObjectsOfType<PlayMakerFSM>(true)
                .Where(machine => (machine.gameObject.name == _object || machine.gameObject.name == _object + "(Clone)")
                    && machine.FsmName == _fsm)
                .OrderByDescending(machine => machine.gameObject.activeInHierarchy)
                .FirstOrDefault();
            if (fsm == null) return StepResult.Waiting("waiting for fight FSM; available: " + string.Join(", ",
                Object.FindObjectsOfType<PlayMakerFSM>(true).Where(machine => machine.gameObject.name.Contains(_object)
                    || machine.FsmName == _fsm).Select(machine => machine.gameObject.name + " / " + machine.FsmName)));
            if (_state != null) fsm.SetState(_state);
            if (_event != null) fsm.SendEvent(_event);
            return StepResult.Succeeded($"state {fsm.ActiveStateName}");
        }
    }
}
