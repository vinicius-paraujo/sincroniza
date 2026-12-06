using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Currency;

public sealed class EnemyCoins
{
    private readonly Dictionary<uint, EnemyCoin> _coins = new Dictionary<uint, EnemyCoin>();
    private readonly Dictionary<(ushort, uint), uint> _sources = new Dictionary<(ushort, uint), uint>();
    private uint _next;

    public EnemyCoin Spawn(ushort player, uint token, string scene, int value)
    {
        if (token == 0 || string.IsNullOrWhiteSpace(scene) || (value != 1 && value != 5 && value != 25)) return null;
        if (_sources.TryGetValue((player, token), out uint known))
        {
            return _coins.TryGetValue(known, out EnemyCoin existing) && existing.Scene == scene && existing.Value == value ? existing : null;
        }
        var coin = new EnemyCoin(++_next, player, token, scene, value);
        _coins.Add(coin.Id, coin);
        _sources.Add((player, token), coin.Id);
        return coin;
    }

    public int Collect(uint id, string scene)
    {
        if (!_coins.TryGetValue(id, out EnemyCoin coin) || coin.Collected || coin.Scene != scene) return 0;
        coin.Collected = true;
        return coin.Value;
    }

    /// <summary>Only the game that made a coin simulates its fall, so only that game may say where it came to rest.</summary>
    public bool MayPlace(uint id, ushort player, string scene) =>
        _coins.TryGetValue(id, out EnemyCoin coin) && !coin.Collected && coin.Player == player && coin.Scene == scene;

    public bool Available(uint id) => _coins.TryGetValue(id, out EnemyCoin coin) && !coin.Collected;

    public void LeaveScene(string scene)
    {
        foreach (uint id in _coins.Values.Where(coin => coin.Scene == scene).Select(coin => coin.Id).ToArray()) _coins.Remove(id);
        // Source receipts survive room cleanup, so a delayed spawn cannot recreate a discarded reward.
    }

    public void Disconnect(ushort player)
    {
        foreach ((ushort, uint) key in _sources.Keys.Where(key => key.Item1 == player).ToArray()) _sources.Remove(key);
    }
}

public sealed class EnemyCoin
{
    public EnemyCoin(uint id, ushort player, uint token, string scene, int value)
    {
        Id = id; Player = player; Token = token; Scene = scene; Value = value;
    }
    public uint Id { get; }
    public ushort Player { get; }
    public uint Token { get; }
    public string Scene { get; }
    public int Value { get; }
    public bool Collected { get; internal set; }
}
