using System;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Connects through HKMP's menu to a server on the port in its settings and waits until the host's save
/// has loaded the knight into the room. The first attempt waits for the host to signal it is ready, and a
/// failed attempt is retried only after HKMP has given up on the previous one.
/// </summary>
public sealed class JoinServerStep : IStep
{
    private const float RetrySeconds = 20f;

    private readonly string _address;
    private readonly string _username;
    // Names the test key separately from the shown name, so a renamed player keeps its data in the save.
    private readonly string _keyName;
    private HkmpMenu _menu;
    private DateTime _started;
    private float _lastAttempt;
    private int _attempts;

    public JoinServerStep(string address, string username, string keyName = null)
    {
        _address = string.IsNullOrEmpty(address) ? "127.0.0.1" : address;
        _username = username;
        _keyName = string.IsNullOrEmpty(keyName) ? username : keyName;
    }

    public string Description => $"join the server at {_address} as {_username}";

    public void Start()
    {
        GameManager.instance.gameConfig.disableSaveGame = true;
        _menu = HkmpMenu.Find();
        OwnKey.Use(_keyName);
        // A file from an earlier run is older than this game; a host that becomes ready during this run is not.
        _started = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();
    }

    public StepResult Poll()
    {
        if (Game.InGame && _menu.Connected)
        {
            return StepResult.Succeeded($"joined after {_attempts} attempt(s), in {Game.Scene}");
        }

        if (_attempts == 0 && !HostReadySignal.RaisedSince(_started))
        {
            return StepResult.Waiting($"{Game.Describe()}, waiting for the host");
        }

        if (_menu.Status == "NotConnected" && (_attempts == 0 || Time.unscaledTime - _lastAttempt > RetrySeconds))
        {
            Attempt();
        }

        return StepResult.Waiting($"{Game.Describe()}, client {_menu.Status}, attempt {_attempts}");
    }

    private void Attempt()
    {
        _attempts++;
        _lastAttempt = Time.unscaledTime;
        _menu.PressConnect(_address, _username);
    }
}
