using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Expects the session to stay up with the given number of other players for a few seconds. A local check
/// of the save would still pass after a silent disconnect, so scenarios about the connection assert it here.
/// With inRoom, the other players must also be in this player's room as the client sees it: a client can stay
/// connected and still miss the server's description of the room, and then it shows no one.
/// </summary>
public sealed class ExpectConnectedStep : IStep
{
    private const float Seconds = 3f;
    private readonly int _others;
    private readonly bool _inRoom;
    private float _since;

    public ExpectConnectedStep(int others, bool inRoom = false)
    {
        _others = others;
        _inRoom = inRoom;
    }

    public string Description => $"expect to stay connected with {_others} other player(s){(_inRoom ? " in this room" : "")} for {Seconds} s";

    public void Start() => _since = Time.unscaledTime;

    public StepResult Poll()
    {
        var menu = HkmpMenu.Find();
        // A reconnect in progress is waited for; the step's time limit decides when it has taken too long.
        if (!menu.Connected)
        {
            _since = Time.unscaledTime;
            return StepResult.Waiting($"client {menu.Status}");
        }

        int others = menu.ClientManager.Players.Count(player => !_inRoom || player.IsInLocalScene);
        int required = BarrierProbe.Client.RequiredPlayers;
        // Balancing by room, the game counts only the players in this one.
        if (!menu.ClientManager.ServerSettings.BalanceFightsByRoom && required != _others + 1) { _since = Time.unscaledTime; return StepResult.Waiting($"network has {others} other player(s), but Sincroniza N={required}"); }
        if (others != _others) _since = Time.unscaledTime;
        return others == _others && Time.unscaledTime - _since >= Seconds
            ? StepResult.Succeeded($"connected with {others} other player(s)")
            : StepResult.Waiting($"{others} other player(s)");
    }
}
