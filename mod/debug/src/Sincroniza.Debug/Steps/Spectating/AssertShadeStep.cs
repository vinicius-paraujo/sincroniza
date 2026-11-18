using System.Linq;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class AssertShadeStep : IStep
    {
        private readonly bool _hidden;
        public AssertShadeStep(string expected)
        {
            if (expected != "hidden" && expected != "visible") throw new ScenarioException("Expected shade hidden or visible.");
            _hidden = expected == "hidden";
        }
        public string Description => $"assert recoverable shade {(_hidden ? "hidden" : "visible")}";
        public void Start() { }
        public StepResult Poll()
        {
            var shades = Object.FindObjectsOfType<HealthManager>()
                .Where(health => SpectatorShades.IsShade(health.name)).ToArray();
            if (shades.Length == 0) return StepResult.Waiting("waiting for native recoverable shade");
            var renderers = shades.SelectMany(shade => shade.GetComponentsInChildren<Renderer>(true)).ToArray();
            if (renderers.Length == 0 || renderers.Any(renderer => renderer.forceRenderingOff != _hidden))
                return StepResult.Waiting("waiting for shade rendering override");
            if (shades.Any(shade => shade.isDead || shade.hp <= 0)) return StepResult.Failed("shade died instead of being hidden");
            if (!_hidden && !renderers.Any(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy))
                return StepResult.Waiting("shade override restored, waiting for native visible renderer");
            return StepResult.Succeeded($"{shades.Length} live shade(s), {renderers.Length} renderers, hidden {_hidden}, Geo pool {PlayerData.instance.geoPool}");
        }
    }
}
