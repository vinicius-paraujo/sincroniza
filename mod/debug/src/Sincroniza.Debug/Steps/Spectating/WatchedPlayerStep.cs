using Hkmp.Api.Client;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

// Checks who the spectator watches, optionally after switching with the same call the left and right buttons make.
// With seek, it keeps pressing right until the named player is watched, so a scenario can pick a target without
// knowing which one the spectator started on.
public sealed class WatchedPlayerStep : IStep
{
    private readonly string _username;
    private readonly int _direction;
    private readonly bool _seek;
    private bool _moved;
    private float _nextSeek;

    public WatchedPlayerStep(string username, int direction, bool seek = false)
    {
        _username = username;
        _direction = direction;
        _seek = seek;
    }

    public string Description => _seek ? $"switch until the spectator watches {_username}"
        : _direction == 0 ? $"assert the spectator watches {_username}"
        : $"switch {(_direction < 0 ? "left" : "right")} and watch {_username}";

    public void Start() { }

    public StepResult Poll()
    {
        SpectatorClient client = Object.FindObjectOfType<SpectatorClient>();
        if (client == null || !client.CameraReady || !client.WatchedPlayerId.HasValue) return StepResult.Waiting("spectator not watching yet");
        if (_direction != 0 && !_moved)
        {
            client.Move(_direction);
            _moved = true;
        }

        IClientPlayer watched = HkmpMenu.Find().ClientManager.GetPlayer(client.WatchedPlayerId.Value);
        string name = watched?.Username ?? "nobody";
        CanvasGroup indicator = GameObject.Find("Sincroniza Spectator Indicator")?.GetComponent<CanvasGroup>();
        CanvasGroup vignette = GameObject.Find("Sincroniza Dream Vignette")?.GetComponent<CanvasGroup>();
        if (name != _username)
        {
            // One press per second leaves time for the switch to reach the camera before the next one.
            if (_seek && Time.unscaledTime >= _nextSeek)
            {
                client.Move(1);
                _nextSeek = Time.unscaledTime + 1f;
            }

            return StepResult.Waiting($"watching {name}");
        }
        if (indicator == null || indicator.alpha < 0.99f || vignette == null || vignette.alpha < 0.99f)
        {
            return StepResult.Waiting($"indicator {indicator?.alpha}, vignette {vignette?.alpha}");
        }

        return StepResult.Succeeded($"watching {name}, indicator and dream border shown");
    }
}
