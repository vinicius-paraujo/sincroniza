using System;
using System.Collections;
using System.Reflection;

namespace Sincroniza.Client.Spectating
{
    // Bottom gates finish the scene entry on landing, which an immaterial knight never does.
    public sealed class SpectatorEntry
    {
        private static readonly MethodInfo FinishEntry = typeof(HeroController).GetMethod("FinishedEnteringScene",
            BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool), typeof(bool) }, null);

        private readonly Func<bool> _finishOnArrival;
        private readonly Action<TransitionPoint> _onEntry;

        public SpectatorEntry(Func<bool> finishOnArrival, Action<TransitionPoint> onEntry = null)
        {
            _finishOnArrival = finishOnArrival;
            _onEntry = onEntry;
        }

        // Without this method, a spectator entering from below would stay in transition behind a dark screen.
        public static bool Available => FinishEntry != null;

        public void Register() => On.HeroController.EnterScene += EnterScene;

        private IEnumerator EnterScene(On.HeroController.orig_EnterScene original, HeroController hero,
            TransitionPoint gate, float delay)
        {
            _onEntry?.Invoke(gate);
            yield return original(hero, gate, delay);
            if (_finishOnArrival() && hero.cState.transitioning)
            {
                FinishEntry.Invoke(hero, new object[] { false, false });
            }
        }
    }
}
