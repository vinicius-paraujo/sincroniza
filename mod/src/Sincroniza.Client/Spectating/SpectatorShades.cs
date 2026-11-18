using System.Collections.Generic;
using UnityEngine;
using Sincroniza.Core.Spectating;

namespace Sincroniza.Client.Spectating
{
    public sealed class SpectatorShades
    {
        private readonly Dictionary<Renderer, bool> _hidden = new Dictionary<Renderer, bool>();

        public static bool ShouldHide(bool activeFight, SpectatorPhase phase, bool remoteSpectator) =>
            activeFight && (remoteSpectator || phase == SpectatorPhase.Dying
                || phase == SpectatorPhase.Returning || phase == SpectatorPhase.Watching);

        public static bool IsShade(string name) => name == "Hollow Shade" || name == "Hollow Shade(Clone)";

        public void Apply(IEnumerable<GameObject> shades, bool hide)
        {
            if (!hide) { Restore(); return; }
            foreach (var shade in shades)
            {
                if (shade == null) continue;
                foreach (var renderer in shade.GetComponentsInChildren<Renderer>(true))
                {
                    if (!_hidden.ContainsKey(renderer)) _hidden.Add(renderer, renderer.forceRenderingOff);
                    // Leave enabled, the FSM, collisions and saved Geo under native ownership.
                    renderer.forceRenderingOff = true;
                }
            }
        }

        public void Restore()
        {
            foreach (var entry in _hidden)
            {
                if (entry.Key != null) entry.Key.forceRenderingOff = entry.Value;
            }
            _hidden.Clear();
        }
    }
}
