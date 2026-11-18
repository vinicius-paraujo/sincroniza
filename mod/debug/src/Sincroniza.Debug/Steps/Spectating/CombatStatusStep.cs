using Sincroniza.Client.Session;
using Sincroniza.Core.Session;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class CombatStatusStep : IStep
    {
        private readonly CombatStatus _status;

        public CombatStatusStep(string status)
        {
            if (!System.Enum.TryParse(status, true, out _status) || _status == CombatStatus.Unknown)
            {
                throw new ScenarioException($"Unknown combat status '{status}'.");
            }
        }

        public string Description => $"report local combat status {_status}";
        public void Start() { }

        public StepResult Poll()
        {
            var combat = Object.FindObjectOfType<CombatPlayers>();
            if (combat == null) return StepResult.Failed("Sincroniza combat states not loaded");
            combat.Spectating = _status == CombatStatus.Spectating;
            // Death without the respawn flow keeps this scenario in the arena; that flow has its own tests.
            PlayerData.instance.SetInt("health", _status == CombatStatus.Dead ? 0 : 5);
            return StepResult.Succeeded();
        }
    }
}
