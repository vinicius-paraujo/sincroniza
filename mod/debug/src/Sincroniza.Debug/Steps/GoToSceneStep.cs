using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Moves the knight to a room through one of its gates, as a normal room transition would,
    /// and waits until the room is loaded. A spectator's knight never regains control, so control
    /// is not part of the condition.
    /// </summary>
    public sealed class GoToSceneStep : IStep {
        private readonly string _scene;
        private readonly string _gate;

        public GoToSceneStep(string scene, string gate) {
            _scene = scene;
            _gate = gate;
        }

        public string Description => $"go to {_scene} through {_gate}";

        public void Start() {
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo {
                SceneName = _scene,
                EntryGateName = _gate,
                EntryDelay = 0f,
                WaitForSceneTransitionCameraFade = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
        }

        public StepResult Poll() =>
            Game.InGame && Game.Scene == _scene ? StepResult.Succeeded() : StepResult.Waiting(Game.Describe());
    }
}
