using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Writes the room this copy is in and how HKMP sees its role there, for the report.</summary>
    public sealed class ClientRoomStep : IStep
    {
        public string Description => "record this copy's room and role";

        public void Start() { }

        public StepResult Poll() => StepResult.Succeeded($"{Game.Describe()}; scene host {HkmpMenu.Find().ClientManager.IsSceneHost}");
    }
}
