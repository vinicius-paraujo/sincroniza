using System.Linq;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Records the camera mode, the lock areas holding it and where the camera and the knight are.
    /// </summary>
    public sealed class ObserveCameraStep : IStep
    {
        private readonly string _label;

        public ObserveCameraStep(string label)
        {
            _label = label;
        }

        public string Description => $"observe camera: {_label}";

        public void Start()
        {
        }

        public StepResult Poll()
        {
            var camera = GameManager.instance.cameraCtrl;
            var locks = camera.lockZoneList.Count == 0
                ? "none"
                : string.Join(", ", camera.lockZoneList.Select(area => area.name).ToArray());
            return StepResult.Succeeded(
                $"mode {camera.mode}, locks [{locks}], camera {Format.Position(camera.transform.position)}, " +
                $"knight {Format.Position(HeroController.instance.transform.position)}, {Game.Describe()}");
        }
    }
}
