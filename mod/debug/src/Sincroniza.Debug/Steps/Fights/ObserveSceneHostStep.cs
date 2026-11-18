using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Records whether this player believes it hosts the room, without expecting either answer.</summary>
    public sealed class ObserveSceneHostStep : IStep
    {
        public string Description => "observe the scene host role";
        public void Start() { }
        public StepResult Poll()
        {
            var menu = HkmpMenu.Find();
            return StepResult.Succeeded($"scene host {menu.Connected && menu.ClientManager.IsSceneHost}, client {menu.Status}, scene {Game.Scene}");
        }
    }
}
