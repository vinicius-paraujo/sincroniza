using System.Collections.Generic;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Arms <see cref="NextLoadPatch"/>, for tests where a person loads the save through the game's menus.
    /// </summary>
    public sealed class ArmNextLoadStep : IStep {
        private readonly int _slot;
        private readonly Dictionary<string, bool> _fields;
        private readonly string _scene;
        private readonly string[] _forget;
        private readonly string _gate;

        public ArmNextLoadStep(int slot, Dictionary<string, bool> fields, string scene, string[] forget, string gate) {
            _slot = slot;
            _fields = fields;
            _scene = scene;
            _forget = forget;
            _gate = gate;
        }

        public string Description => $"prepare save slot {_slot} for {_scene} through {_gate}";

        public void Start() => NextLoadPatch.Arm(_slot, _fields, _scene, _forget, _gate);

        public StepResult Poll() => StepResult.Succeeded();
    }
}
