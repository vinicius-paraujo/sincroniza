using System;
using System.Collections;

namespace Sincroniza.Client.Spectating
{
    // Keeps the screen dark from the death until the camera is on the watched player.
    public sealed class SpectatorFade
    {
        private readonly Func<bool> _hold;

        public SpectatorFade(Func<bool> hold)
        {
            _hold = hold;
        }

        public void Register()
        {
            On.CameraController.FadeSceneIn += (original, camera) =>
            {
                if (!_hold()) original(camera);
            };
            On.CameraController.FadeInFailSafe += FadeInFailSafe;
        }

        private IEnumerator FadeInFailSafe(On.CameraController.orig_FadeInFailSafe original, CameraController camera)
        {
            var routine = original(camera);
            while (routine.MoveNext())
            {
                yield return routine.Current;
                // The native timeout sends its event directly to the FSM, bypassing FadeSceneIn.
                if (_hold()) yield break;
            }
        }
    }
}
