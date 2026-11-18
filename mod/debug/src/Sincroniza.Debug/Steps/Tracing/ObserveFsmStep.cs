using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Records the active state of a state machine, or fails when the machine is not in the room.
    /// </summary>
    public sealed class ObserveFsmStep : IStep
    {
        private readonly string _object;
        private readonly string _fsm;

        public ObserveFsmStep(string obj, string fsm)
        {
            _object = obj;
            _fsm = fsm;
        }

        public string Description => $"observe {_object} / {_fsm}";

        public void Start()
        {
        }

        public StepResult Poll()
        {
            var machine = Object.FindObjectsOfType<PlayMakerFSM>(true)
                .Where(f => (f.gameObject.name == _object || f.gameObject.name == _object + "(Clone)") && f.FsmName == _fsm)
                .OrderByDescending(f => f.gameObject.activeInHierarchy).FirstOrDefault();
            return machine == null
                ? StepResult.Failed($"not found in {Game.Scene}")
                : StepResult.Succeeded($"state {machine.ActiveStateName}, active {machine.gameObject.activeInHierarchy}, enabled {machine.enabled}");
        }
    }
}
