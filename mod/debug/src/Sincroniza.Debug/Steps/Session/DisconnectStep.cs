using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    public sealed class DisconnectStep : IStep
    {
        public string Description => "disconnect the local HKMP client";
        public void Start() => HkmpMenu.Find().ClientManager.Disconnect();
        public StepResult Poll() => !HkmpMenu.Find().Connected ? StepResult.Succeeded() : StepResult.Waiting("disconnecting");
    }
}
