using System;
using System.Linq;
using GlobalEnums;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>What the last <see cref="ConnectObservingSaveStep"/> of this copy saw, for the steps after it.</summary>
internal static class JoinObservation
{
    /// <summary>Whether the player was asked for a save of their own, or null before the connection settled.</summary>
    public static bool? AskedForSave { get; set; }
}

/// <summary>
/// Connects to the host on this machine and records where the player ends up: straight in the host's world, or at
/// the save selection, as a player who hosts. Either answer passes, so the same scenario measures both.
/// </summary>
public sealed class ConnectObservingSaveStep : IStep
{
    // The selection opens a moment after the connection; it must stay up for this long to count as asked.
    private const float SettledSeconds = 2f;

    private readonly string _username;
    private readonly string _port;
    private HkmpMenu _menu;
    private DateTime _started;
    private float _askedSince = -1f;
    private bool _pressed;

    public ConnectObservingSaveStep(string username, string port)
    {
        _username = username;
        _port = port;
    }

    public string Description => $"connect as {_username} and observe whether a save is asked for";

    public void Start()
    {
        JoinObservation.AskedForSave = null;
        GameManager.instance.gameConfig.disableSaveGame = true;
        _menu = HkmpMenu.Find();
        OwnKey.Use(_username);
        _started = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();
    }

    public StepResult Poll()
    {
        if (!_pressed)
        {
            if (!HostReadySignal.RaisedSince(_started)) return StepResult.Waiting("waiting for the host");
            _pressed = true;
            _menu.PressConnect("127.0.0.1", _username, _port);
        }

        if (!_menu.Connected) return StepResult.Waiting($"{Game.Describe()}, client {_menu.Status}");
        if (Game.InGame)
        {
            JoinObservation.AskedForSave = false;
            return StepResult.Succeeded($"save selection shown False, {_menu.Synchronization}, in {Game.Scene}");
        }

        if (UIManager.instance.menuState != MainMenuState.SAVE_PROFILES)
        {
            _askedSince = -1f;
            return StepResult.Waiting(Game.Describe());
        }

        if (_askedSince < 0f) _askedSince = Time.unscaledTime;
        if (Time.unscaledTime - _askedSince < SettledSeconds) return StepResult.Waiting("save selection showing");
        JoinObservation.AskedForSave = true;
        return StepResult.Succeeded($"save selection shown True, {_menu.Synchronization}");
    }
}

/// <summary>Picks the given save if the player was asked for one, and waits until the knight is in the room.</summary>
public sealed class EnterAfterConnectStep : IStep
{
    private readonly int _slot;

    public EnterAfterConnectStep(int slot) => _slot = slot;

    public string Description => $"enter the game, with save slot {_slot} if one is asked for";

    public void Start()
    {
        if (JoinObservation.AskedForSave == true) GameManager.instance.LoadGameFromUI(_slot);
    }

    public StepResult Poll()
    {
        var menu = HkmpMenu.Find();
        return Game.InGame && menu.Connected
            ? StepResult.Succeeded($"in {Game.Scene}")
            : StepResult.Waiting($"{Game.Describe()}, client {menu.Status}");
    }
}

/// <summary>Records the synchronisation this copy believes in and the living enemies it shows, to compare copies.</summary>
public sealed class ObserveSyncStep : IStep
{
    public string Description => "observe the synchronisation and the living enemies";

    public void Start() { }

    public StepResult Poll()
    {
        string[] alive = UnityEngine.Object.FindObjectsOfType<HealthManager>()
            .Where(enemy => enemy.gameObject.activeInHierarchy && !enemy.isDead && enemy.hp > 0)
            .Select(enemy => $"{enemy.name.Replace("(Clone)", "")} {(Vector2)enemy.transform.position} hp {enemy.hp}")
            .OrderBy(text => text, StringComparer.Ordinal).ToArray();
        return StepResult.Succeeded($"{HkmpMenu.Find().Synchronization}, scene {Game.Scene}, {alive.Length} alive: {string.Join("; ", alive)}");
    }
}

/// <summary>Requires that the player entered the host's world without being asked for a save.</summary>
public sealed class ExpectEnteredWithoutSaveStep : IStep
{
    public string Description => "expect to have entered the host's world without choosing a save";

    public void Start() { }

    public StepResult Poll() => JoinObservation.AskedForSave == false
        ? StepResult.Succeeded("no save was asked for")
        : StepResult.Failed("the player was asked for a save, as if hosting");
}
