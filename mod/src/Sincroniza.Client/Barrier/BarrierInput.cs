using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// Feeds the barrier with the frame loop and the dash button, which is how a player leaves a wait.
    /// The pause button is not used because on a keyboard it is Esc, which opens the menu.
    /// </summary>
    public sealed class BarrierInput : MonoBehaviour
    {
        private BarrierClient _client;

        public static void Attach(BarrierClient client)
        {
            var host = new GameObject("Sincroniza Barrier");
            DontDestroyOnLoad(host);
            host.AddComponent<BarrierInput>()._client = client;
        }

        private void Update()
        {
            var input = InputHandler.Instance;
            var leavePressed = input != null && input.inputActions.dash.WasPressed;
            _client.Tick(leavePressed);
        }
    }
}
