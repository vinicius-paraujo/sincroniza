using System.Linq;
using Hkmp.Api.Client;

namespace Sincroniza.Client.Session;

/// <summary>
/// The players a fight waits for and is balanced for: everyone connected or, when the host balances fights by room,
/// those in the local room.
/// </summary>
public sealed class CountedPlayers
{
    private readonly IClientManager _manager;
    private readonly PlayerCountReceiver _connected;

    public CountedPlayers(IClientManager manager, PlayerCountReceiver connected)
    {
        _manager = manager;
        _connected = connected;
    }

    private bool ByRoom => _manager.ServerSettings.BalanceFightsByRoom;

    /// <summary>How many they are, the local player included; zero while disconnected.</summary>
    public int Count => ByRoom && _connected.Count > 0 ? 1 + _manager.Players.Count(Includes) : _connected.Count;

    public bool Includes(IClientPlayer player) => !ByRoom || player.IsInLocalScene;
}
