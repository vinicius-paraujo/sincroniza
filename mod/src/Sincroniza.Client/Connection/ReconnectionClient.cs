using Hkmp.Api.Client;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Connection;

/// <summary>
/// Shows a player what happens while HKMP takes a silent server back: the game pauses with the reconnection screen,
/// goes on once the connection is back and returns to the menu when it is lost for good. When and how to try again
/// is HKMP's; this class only follows the states of the connection. The host's connection to its own server never
/// travels a network, so the host never pauses.
/// </summary>
public sealed class ReconnectionClient : MonoBehaviour
{
    private const float FadedAlpha = 0.3f;
    private const float RestoredSeconds = 1.5f;

    private readonly GamePause _pause = new GamePause();
    private IClientManager _manager;
    private ReconnectionScreen _screen;
    private Localizer _texts;
    private ILog _log;
    private ConnectionState _previous = ConnectionState.Disconnected;
    private float _since;
    private float _hideAt = -1f;

    public static void Attach(IClientManager manager, Localizer texts, ILog log)
    {
        var host = new GameObject("Sincroniza Reconnection Client");
        DontDestroyOnLoad(host);
        ReconnectionClient client = host.AddComponent<ReconnectionClient>();
        client._manager = manager;
        client._texts = texts;
        client._log = log;
        client._screen = ReconnectionScreen.Create(texts);
        client._manager.StayInGameOnTimeout = true;
        client._manager.ConnectionStateChanged += client.OnStateChanged;
    }

    private static float Now => Time.unscaledTime;

    private void OnStateChanged(ConnectionState state)
    {
        ConnectionState previous = _previous;
        _previous = state;

        if (state == ConnectionState.Resuming && previous == ConnectionState.Connected) Lost();
        else if (state == ConnectionState.Connected && previous == ConnectionState.Resuming) Restored();
        else if (state == ConnectionState.Failed && previous == ConnectionState.Resuming) Failed();
    }

    private void Lost()
    {
        if (_manager.IsHostingServer || HeroController.instance == null) return;
        _log.Warn("The server stopped answering; pausing the game until it is back.");
        _since = Now;
        _hideAt = -1f;
        _pause.Pause();
        FadeOthers(FadedAlpha);
    }

    private void Restored()
    {
        if (!_pause.Paused) return;
        _log.Info("The server answered again; the game goes on.");
        _pause.Resume();
        FadeOthers(1f);
        _screen.ShowRestored();
        _hideAt = Now + RestoredSeconds;

        // While the player was away the server handed its rooms to others, so the room is entered again as it now is.
        string entrance = RoomReload.Reload();
        if (entrance == null) _log.Warn("No entrance found to enter the room again after reconnecting.");
        else _log.Info($"Entering {entrance} again after reconnecting.");
    }

    private void Failed()
    {
        if (!_pause.Paused) return;
        _log.Warn("The server did not come back; returning to the menu.");
        ReturnToMenu();
        _screen.ShowFailed(_screen.Hide);
    }

    private void Update()
    {
        if (_pause.Paused)
        {
            _pause.Hold();
            _screen.ShowReconnecting(Counter(), Leave);
            return;
        }

        if (_hideAt >= 0f && Now >= _hideAt)
        {
            _hideAt = -1f;
            _screen.Hide();
        }
    }

    private string Counter()
    {
        int elapsed = (int)(Now - _since);
        string time = $"{elapsed / 60}:{elapsed % 60:00}";
        int attempts = _manager.ResumeAttempts;
        return attempts == 0 ? time : _texts.Get("reconnect.attempt", attempts, time);
    }

    private void Leave()
    {
        _log.Info("The player left for the menu while reconnecting.");
        ReturnToMenu();
        _screen.Hide();
    }

    private void ReturnToMenu()
    {
        _pause.Resume();
        FadeOthers(1f);
        _manager.Disconnect();
        // The save is not written: what happened while the server was away does not count.
        GameManager.instance.StartCoroutine(GameManager.instance.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
    }

    // The other players stop moving while their updates are missing; fading them says they are not live.
    private void FadeOthers(float alpha)
    {
        foreach (IClientPlayer player in _manager.Players)
        {
            if (!player.IsInLocalScene || player.PlayerObject == null) continue;
            foreach (tk2dSprite sprite in player.PlayerObject.GetComponentsInChildren<tk2dSprite>())
            {
                Color color = sprite.color;
                sprite.color = new Color(color.r, color.g, color.b, alpha);
            }
        }
    }
}
