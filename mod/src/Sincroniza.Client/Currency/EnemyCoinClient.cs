using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sincroniza.Client.Currency;

/// <summary>
/// Shares the coins that enemies drop and that geo rocks and chests fling: the game that makes a coin announces it,
/// every game in the room shows it, and the server pays the group once for whoever picks it up.
/// </summary>
public sealed class EnemyCoinClient : MonoBehaviour
{
    // The world's coin sources, by the name of the machine that flings them; enemies are caught by their death.
    private const string RemotePlayerContainer = "Player Container";
    private const string HitsLeft = "Hits";
    private const float RestingSpeed = 0.05f;
    private const float RestingSeconds = 0.5f;
    private static readonly HashSet<string> WorldSources = new HashSet<string> { "Geo Rock", "Chest Control" };

    private readonly Dictionary<uint, EnemyCoinView> _pending = new Dictionary<uint, EnemyCoinView>();
    private readonly Dictionary<uint, EnemyCoinView> _views = new Dictionary<uint, EnemyCoinView>();
    private readonly Dictionary<uint, EnemyCoinPacket> _waiting = new Dictionary<uint, EnemyCoinPacket>();
    private readonly HashSet<uint> _seen = new HashSet<uint>();
    private readonly HashSet<uint> _collected = new HashSet<uint>();
    private readonly HashSet<uint> _placed = new HashSet<uint>();
    private readonly Dictionary<int, GeoControl> _prefabs = new Dictionary<int, GeoControl>();
    private IClientAddonNetworkSender<PacketId> _sender;
    private INetClient _network;
    private WalletClient _wallet;
    private ILog _log;
    private Type _replicaType;
    private uint _token;
    private uint _claim;
    // Machines struck by another player's swing, with the state whose count of that hit this game skips.
    private readonly Dictionary<HutongGames.PlayMaker.Fsm, string> _uncounted = new Dictionary<HutongGames.PlayMaker.Fsm, string>();
    private (HutongGames.PlayMaker.Fsm Machine, string State, int Frame) _lastClaim;
    private Drop _drop;
    private EnemyCoinView _pickup;

    private bool Connected => _network.IsConnected && _wallet.Ready;

    public static void Attach(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, WalletClient wallet, ILog log)
    {
        var host = new GameObject("Sincroniza Enemy Coins");
        DontDestroyOnLoad(host);
        EnemyCoinClient client = host.AddComponent<EnemyCoinClient>();
        client._network = network; client._sender = sender; client._wallet = wallet; client._log = log;
        // HKMP adds this component only to the visual replica, including enemies spawned during a fight.
        client._replicaType = typeof(ClientAddon).Assembly.GetType("Hkmp.Fsm.PositionInterpolation");
        if (client._replicaType == null)
        {
            log.Error("Shared enemy coins unavailable: HKMP's replica marker was not found.");
            Destroy(host);
            return;
        }
        client.Register(manager, receiver);
    }

    private void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
    {
        On.HealthManager.Die += EnemyDied;
        On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.OnEnter += (original, action) =>
            FromWorld(action.Fsm, () => original(action));
        On.HutongGames.PlayMaker.Actions.SpawnFromPool.OnEnter += (original, action) =>
            FromWorld(action.Fsm, () => original(action));
        On.HutongGames.PlayMaker.Actions.IntOperator.OnEnter += CountHit;
        On.GeoControl.OnEnable += CoinEnabled;
        On.GeoControl.OnTriggerEnter2D += CoinTouched;
        On.HeroController.AddGeo += AddGeo;
        receiver.RegisterPacketHandler<EnemyCoinPacket>(PacketId.EnemyCoinSpawn, Spawned);
        receiver.RegisterPacketHandler<EnemyCoinRestPacket>(PacketId.EnemyCoinRest, Rested);
        receiver.RegisterPacketHandler<EnemyCoinIdPacket>(PacketId.EnemyCoinRefused, Refused);
        receiver.RegisterPacketHandler<RewardCountPacket>(PacketId.RewardCount, Counted);
        receiver.RegisterPacketHandler<EnemyCoinIdPacket>(PacketId.EnemyCoinCollected, packet =>
        {
            _collected.Add(packet.Id);
            _waiting.Remove(packet.Id);
            if (_views.TryGetValue(packet.Id, out EnemyCoinView view)) { view.Remove(); _views.Remove(packet.Id); }
        });
        manager.DisconnectEvent += () =>
        {
            // A disconnected game resumes native pickups with the coins that are still on its screen.
            foreach (EnemyCoinView view in _views.Values.Concat(_pending.Values))
            {
                if (view.Current) view.Control.GetComponent<EnemyCoinBody>().View = null;
            }
            _pending.Clear(); _views.Clear(); _waiting.Clear(); _seen.Clear(); _collected.Clear(); _placed.Clear();
        };
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (previous, _) =>
        {
            foreach (KeyValuePair<uint, EnemyCoinView> pair in _views.Where(pair => pair.Value.Scene == previous.name).ToArray())
            {
                pair.Value.Remove(); _views.Remove(pair.Key); _seen.Remove(pair.Key);
            }
        };
    }

    private void EnemyDied(On.HealthManager.orig_Die original, HealthManager enemy, float? direction, AttackTypes attack, bool ignoreEvasion)
    {
        if (!Connected) { original(enemy, direction, attack, ignoreEvasion); return; }
        Capture(enemy.GetComponent(_replicaType) != null, () => original(enemy, direction, attack, ignoreEvasion));
    }

    /// <summary>
    /// The game of the player who struck a rock or opened a chest announces its coins. Another player's swings are
    /// shown in this game too and can strike its copy of the rock, so the coins of such a hit are hidden here.
    /// Coins flung inside an enemy's death were already caught by it.
    /// </summary>
    private void FromWorld(HutongGames.PlayMaker.Fsm machine, Action fling)
    {
        if (!Connected || _drop != null || !WorldSources.Contains(machine.Name)) { fling(); return; }
        Reward reward = ClaimFor(machine);
        // A reward paid once is settled by the server alone: a rock broken by two players at once breaks in both games,
        // each seeing the other's swing last, and only one of them may be paid.
        bool replica = CountsHit(machine) && StruckByAnotherPlayer(machine);
        if (replica) _uncounted[machine] = machine.ActiveStateName;
        Capture(replica, fling, replica ? null : reward);
    }

    /// <summary>
    /// Names the reward a machine is paying, so the server pays it once even when every game's copy pays it.
    /// The flings of one state in one frame are one reward, such as a chest's small, medium and large coins.
    /// </summary>
    private Reward ClaimFor(HutongGames.PlayMaker.Fsm machine)
    {
        (HutongGames.PlayMaker.Fsm, string, int) key = (machine, machine.ActiveStateName, Time.frameCount);
        if (!_lastClaim.Equals(key)) { _lastClaim = key; _claim++; }
        return new Reward
        {
            Claim = _claim,
            Source = Source(machine.GameObject.name, machine.Name),
            State = machine.ActiveStateName,
            // A rock pays before it counts the hit, so its count here is the hit being paid.
            // A copy already at zero still counts a late swing as a hit, never as the reward paid once.
            Number = CountsHit(machine) ? System.Math.Max(1, machine.Variables.FindFsmInt(HitsLeft).Value) : 0,
        };
    }

    /// <summary>
    /// Another player's swing shown here strikes this game's copy of a rock too, sometimes more than once, while the
    /// striker's game counts the hit and HKMP shares that count. Counting it here as well would break the rock early.
    /// </summary>
    private void CountHit(On.HutongGames.PlayMaker.Actions.IntOperator.orig_OnEnter original, HutongGames.PlayMaker.Actions.IntOperator action)
    {
        bool struck = _uncounted.TryGetValue(action.Fsm, out string state);
        _uncounted.Remove(action.Fsm);
        if (struck && state == action.Fsm.ActiveStateName && action.storeResult?.Name == HitsLeft) { action.Finish(); return; }
        original(action);
    }

    // The state that pays for a hit is the one that takes the hit off the count; a final payout leaves the count alone.
    private static bool CountsHit(HutongGames.PlayMaker.Fsm machine) =>
        machine.ActiveState?.Actions.OfType<HutongGames.PlayMaker.Actions.IntOperator>().Any(action => action.storeResult?.Name == HitsLeft) == true;

    private static string Source(string objectName, string machineName) => objectName + "/" + machineName;

    // A rock keeps the object that hit it; HKMP shows another player's attacks under that player's container.
    private static bool StruckByAnotherPlayer(HutongGames.PlayMaker.Fsm machine)
    {
        GameObject damager = machine.Variables.FindFsmGameObject("Damager")?.Value;
        for (Transform part = damager != null ? damager.transform : null; part != null; part = part.parent)
        {
            if (part.name.StartsWith(RemotePlayerContainer, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    /// <summary>Runs the game's code that makes coins and announces the coins it made, or hides them on a replica.</summary>
    private void Capture(bool replica, Action makeCoins, Reward reward = null)
    {
        Drop previous = _drop;
        var capture = new Drop { Replica = replica, Reward = reward };
        _drop = capture;
        try { makeCoins(); }
        finally
        {
            _drop = previous;
            foreach (EnemyCoinView coin in capture.Coins)
            {
                try { Publish(coin); }
                catch (Exception error) { _log.Error($"Could not publish enemy coin: {error}"); }
            }
        }
    }

    private void CoinEnabled(On.GeoControl.orig_OnEnable original, GeoControl coin)
    {
        original(coin);
        EnemyCoinBody body = coin.GetComponent<EnemyCoinBody>();
        // The pool hands out coins again, and one hidden while its reward waited must not come back hidden.
        if (body != null) { body.View = null; EnemyCoinView.Display(coin, true); }
        if (_drop == null || !Connected) return;
        if (_drop.Replica) { coin.Disable(0); return; }
        var view = new EnemyCoinView { Control = coin, Scene = ActiveScene(), Token = ++_token, Made = true, Reward = _drop.Reward };
        // Until the server decides the reward is this game's, its coins can be neither seen nor taken.
        if (view.Reward != null) view.Show(false);
        Bind(view);
        _pending.Add(view.Token, view);
        _drop.Coins.Add(view);
    }

    private void Publish(EnemyCoinView view)
    {
        if (!view.Current) return;
        GeoControl control = view.Control;
        Vector3 position = control.transform.position;
        Vector2 velocity = control.GetComponent<Rigidbody2D>().velocity;
        _sender.SendEvent(PacketId.EnemyCoinSpawn, new EnemyCoinPacket
        {
            Token = view.Token,
            Scene = view.Scene,
            Value = control.sizes[control.type].value,
            X = position.x,
            Y = position.y,
            VelocityX = velocity.x,
            VelocityY = velocity.y,
            Claim = view.Reward?.Claim ?? 0,
            Source = view.Reward?.Source ?? "",
            State = view.Reward?.State ?? "",
            Number = view.Reward?.Number ?? 0,
        });
    }

    private void CoinTouched(On.GeoControl.orig_OnTriggerEnter2D original, GeoControl control, Collider2D collision)
    {
        EnemyCoinView previous = _pickup;
        _pickup = Connected && collision.CompareTag("HeroBox") ? control.GetComponent<EnemyCoinBody>()?.View : null;
        try { original(control, collision); }
        finally { _pickup = previous; }
    }

    private void AddGeo(On.HeroController.orig_AddGeo original, HeroController hero, int amount)
    {
        if (_pickup == null || !Connected) { original(hero, amount); return; }
        // Native pickup effects continue, while the server awards the denomination stored at spawn.
        _pickup.Picked = true;
        if (_pickup.Id != 0) Claim(_pickup.Id);
    }

    private void Claim(uint id) => _sender.SendEvent(PacketId.EnemyCoinCollect, new EnemyCoinIdPacket { Id = id });

    private void Spawned(EnemyCoinPacket packet)
    {
        if (!_seen.Add(packet.Id)) return;
        if (packet.Local && _pending.TryGetValue(packet.Token, out EnemyCoinView native))
        {
            _pending.Remove(packet.Token);
            native.Id = packet.Id;
            native.Show(true);
            if (_collected.Contains(packet.Id)) { native.Remove(); return; }
            if (native.Picked) Claim(packet.Id);
            else _views.Add(packet.Id, native);
            return;
        }
        if (!_collected.Contains(packet.Id)) _waiting[packet.Id] = packet;
    }

    private void Update()
    {
        if (!Connected || HeroController.instance == null || HeroController.instance.cState.transitioning) return;
        foreach (EnemyCoinPacket packet in _waiting.Values.Where(packet => packet.Scene == ActiveScene()).ToArray())
        {
            if (!SpawnReplica(packet)) continue;
            _waiting.Remove(packet.Id);
        }
        foreach (KeyValuePair<uint, EnemyCoinView> pair in _views.Where(pair => pair.Value.Made && !pair.Value.RestReported).ToArray())
            ReportRestOnceStill(pair.Key, pair.Value);
    }

    // Each game simulates a coin's fall on its own and can land it elsewhere, so the game that made it decides.
    private void ReportRestOnceStill(uint id, EnemyCoinView view)
    {
        if (!view.Current) return;
        if (view.Control.GetComponent<Rigidbody2D>().velocity.magnitude > RestingSpeed) { view.StillSince = -1; return; }
        if (view.StillSince < 0) { view.StillSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - view.StillSince < RestingSeconds) return;
        view.RestReported = true;
        Vector3 position = view.Control.transform.position;
        _sender.SendEvent(PacketId.EnemyCoinRest, new EnemyCoinRestPacket { Id = id, X = position.x, Y = position.y });
    }

    private void Rested(EnemyCoinRestPacket packet)
    {
        if (_waiting.TryGetValue(packet.Id, out EnemyCoinPacket waiting))
        {
            waiting.X = packet.X; waiting.Y = packet.Y; waiting.VelocityX = 0; waiting.VelocityY = 0;
            _placed.Add(packet.Id);
            return;
        }
        if (!_views.TryGetValue(packet.Id, out EnemyCoinView view) || !view.Current) return;
        view.Control.transform.position = new Vector3(packet.X, packet.Y, view.Control.transform.position.z);
        view.Control.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        view.Placed = true;
    }

    // Another game was paid this reward first, so the coins this game made for it go away unseen.
    private void Refused(EnemyCoinIdPacket packet)
    {
        if (!_pending.TryGetValue(packet.Id, out EnemyCoinView view)) return;
        _pending.Remove(packet.Id);
        view.Remove();
    }

    // The server counted a hit this game's copy missed; the copy takes the lower count, and HKMP shares it as usual.
    private void Counted(RewardCountPacket packet)
    {
        if (packet.Scene != ActiveScene()) return;
        foreach (PlayMakerFSM machine in Object.FindObjectsOfType<PlayMakerFSM>())
        {
            if (Source(machine.gameObject.name, machine.FsmName) != packet.Source) continue;
            HutongGames.PlayMaker.FsmInt hits = machine.FsmVariables.FindFsmInt(HitsLeft);
            if (hits == null) continue;
            if (hits.Value > packet.Left) hits.Value = packet.Left;
            if (packet.Left == 0) BreakIfWhole(machine);
        }
    }

    /// <summary>
    /// A copy that reached zero through the server or HKMP, not through its own last hit, never runs the break that
    /// pays the final reward. Every copy still whole breaks now; the server pays that reward to one of them.
    /// </summary>
    private static void BreakIfWhole(PlayMakerFSM machine)
    {
        string broken = BreakState(machine);
        if (broken == null || Reachable(machine, broken).Contains(machine.ActiveStateName)) return;
        machine.SetState(broken);
    }

    // The state the counting state goes to when its count runs out.
    private static string BreakState(PlayMakerFSM machine)
    {
        foreach (HutongGames.PlayMaker.FsmState state in machine.FsmStates)
        {
            HutongGames.PlayMaker.Actions.IntCompare compare = state.Actions.OfType<HutongGames.PlayMaker.Actions.IntCompare>()
                .FirstOrDefault(action => action.integer1?.Name == HitsLeft && action.equal != null);
            if (compare == null || !state.Actions.OfType<HutongGames.PlayMaker.Actions.IntOperator>().Any(action => action.storeResult?.Name == HitsLeft)) continue;
            return state.Transitions.FirstOrDefault(transition => transition.EventName == compare.equal.Name)?.ToState;
        }
        return null;
    }

    private static HashSet<string> Reachable(PlayMakerFSM machine, string start)
    {
        var seen = new HashSet<string> { start };
        var next = new Queue<string>(seen);
        while (next.Count > 0)
        {
            string name = next.Dequeue();
            HutongGames.PlayMaker.FsmState state = machine.FsmStates.FirstOrDefault(candidate => candidate.Name == name);
            if (state == null) continue;
            foreach (HutongGames.PlayMaker.FsmTransition transition in state.Transitions)
            {
                if (seen.Add(transition.ToState)) next.Enqueue(transition.ToState);
            }
        }
        return seen;
    }

    private bool SpawnReplica(EnemyCoinPacket packet)
    {
        if (!_prefabs.TryGetValue(packet.Value, out GeoControl prefab) || prefab == null)
        {
            prefab = Resources.FindObjectsOfTypeAll<GeoControl>().FirstOrDefault(control => control.sizes[control.type].value == packet.Value);
            if (prefab == null) return false;
            _prefabs[packet.Value] = prefab;
        }
        try
        {
            GeoControl coin = Object.Instantiate(prefab, new Vector3(packet.X, packet.Y, 0), Quaternion.identity);
            coin.gameObject.SetActive(true);
            coin.GetComponent<Rigidbody2D>().velocity = new Vector2(packet.VelocityX, packet.VelocityY);
            var view = new EnemyCoinView { Control = coin, Id = packet.Id, Scene = packet.Scene, Placed = _placed.Remove(packet.Id) };
            Bind(view);
            _views.Add(view.Id, view);
            return true;
        }
        catch (Exception error)
        {
            _log.Error($"Could not instantiate enemy coin {packet.Id}: {error}");
            return false;
        }
    }

    private static void Bind(EnemyCoinView view)
    {
        EnemyCoinBody body = view.Control.GetComponent<EnemyCoinBody>() ?? view.Control.gameObject.AddComponent<EnemyCoinBody>();
        body.View = view;
    }

    private static string ActiveScene() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    private sealed class Drop
    {
        internal bool Replica;
        internal Reward Reward;
        internal readonly List<EnemyCoinView> Coins = new List<EnemyCoinView>();
    }
}
