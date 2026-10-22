using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Expects the session to stay up with the given number of other players for a few seconds. A local check
    /// of the save would still pass after a silent disconnect, so scenarios about the connection assert it here.
    /// </summary>
    public sealed class ExpectConnectedStep : IStep {
        private const float Seconds = 3f;
        private readonly int _others;
        private float _since;

        public ExpectConnectedStep(int others) => _others = others;

        public string Description => $"expect to stay connected with {_others} other player(s) for {Seconds} s";

        public void Start() => _since = Time.unscaledTime;

        public StepResult Poll() {
            var menu = HkmpMenu.Find();
            // A reconnect in progress is waited for; the step's time limit decides when it has taken too long.
            if (!menu.Connected) {
                _since = Time.unscaledTime;
                return StepResult.Waiting($"client {menu.Status}");
            }

            var others = menu.ClientManager.Players.Count;
            if (others != _others) _since = Time.unscaledTime;
            return others == _others && Time.unscaledTime - _since >= Seconds
                ? StepResult.Succeeded($"connected with {others} other player(s)")
                : StepResult.Waiting($"{others} other player(s)");
        }
    }
}
