using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Checks who the spectator watches, optionally after switching with the same call the left and right buttons make.
    public sealed class WatchedPlayerStep : IStep
    {
        private readonly string _username;
        private readonly int _direction;
        private bool _moved;

        public WatchedPlayerStep(string username, int direction)
        {
            _username = username;
            _direction = direction;
        }

        public string Description => _direction == 0 ? $"assert the spectator watches {_username}"
            : $"switch {(_direction < 0 ? "left" : "right")} and watch {_username}";

        public void Start() { }

        public StepResult Poll()
        {
            var client = Object.FindObjectOfType<SpectatorClient>();
            if (client == null || !client.CameraReady || !client.WatchedPlayerId.HasValue) return StepResult.Waiting("spectator not watching yet");
            if (_direction != 0 && !_moved)
            {
                client.Move(_direction);
                _moved = true;
            }

            var watched = HkmpMenu.Find().ClientManager.GetPlayer(client.WatchedPlayerId.Value);
            var name = watched?.Username ?? "nobody";
            var indicator = GameObject.Find("Sincroniza Spectator Indicator")?.GetComponent<CanvasGroup>();
            var vignette = GameObject.Find("Sincroniza Dream Vignette")?.GetComponent<CanvasGroup>();
            if (name != _username) return StepResult.Waiting($"watching {name}");
            if (indicator == null || indicator.alpha < 0.99f || vignette == null || vignette.alpha < 0.99f)
            {
                return StepResult.Waiting($"indicator {indicator?.alpha}, vignette {vignette?.alpha}");
            }

            return StepResult.Succeeded($"watching {name}, indicator and dream border shown");
        }
    }
}
