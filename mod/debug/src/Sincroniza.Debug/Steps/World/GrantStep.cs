using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    // Gives the knight an item through the same calls and HUD events the game's own pickups use.
    public sealed class GrantStep : IStep
    {
        private readonly string _item;

        public GrantStep(string item)
        {
            if (item != "mask" && item != "vessel") throw new ScenarioException($"Unknown item '{item}'; use mask or vessel.");
            _item = item;
        }

        public string Description => $"grant a {_item}";

        public void Start()
        {
            if (_item == "mask")
            {
                HeroController.instance.AddToMaxHealth(1);
                PlayMakerFSM.BroadcastEvent("MAX HP UP");
            }
            else
            {
                HeroController.instance.AddToMaxMPReserve(33);
                PlayMakerFSM.BroadcastEvent("NEW SOUL ORB");
            }
        }

        public StepResult Poll() => StepResult.Succeeded(
            $"masks {PlayerData.instance.maxHealthBase}, health {PlayerData.instance.health}/{PlayerData.instance.maxHealth}, " +
            $"soul reserve {PlayerData.instance.MPReserveMax}");
    }
}
