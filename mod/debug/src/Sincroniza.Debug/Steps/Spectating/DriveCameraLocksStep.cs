using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Starts applying camera lock areas from the knight's position, for the rest of the scenario.
    /// </summary>
    public sealed class DriveCameraLocksStep : IStep
    {
        public string Description => "apply camera locks from the knight's position";

        public void Start() => CameraLockDriver.Enable();

        public StepResult Poll() => StepResult.Succeeded();
    }
}
