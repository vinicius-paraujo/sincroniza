using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Modding;
using Sincroniza.Core.Currency;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Currency;

public enum WalletReply { Accepted, Declined, Unavailable }

public sealed class WalletClient
{
    private readonly WalletReplica _replica = new WalletReplica();
    private readonly Dictionary<uint, Action<WalletReply, int>> _callbacks = new Dictionary<uint, Action<WalletReply, int>>();
    private readonly IClientAddonNetworkSender<PacketId> _sender;
    private readonly INetClient _network;
    private readonly ILog _log;
    private uint _sent;
    private ulong _identity = NewIdentity();
    private float _droppedAt = -1f;

    // Long enough for a reconnection after a short network drop, short enough not to freeze a held death.
    private const float ResumeSeconds = 15f;

    public WalletClient(IClientAddonNetworkSender<PacketId> sender, INetClient network, ILog log)
    {
        _sender = sender;
        _network = network;
        _log = log;
    }

    public bool Connected => _network.IsConnected;
    public bool Ready => Connected && _replica.Ready;
    public Func<string, int, bool> NativeWrite { get; set; }

    public void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
    {
        manager.ConnectEvent += Hello;
        manager.DisconnectEvent += Dropped;
        receiver.RegisterPacketHandler<WalletStatePacket>(PacketId.WalletState, Receive);
        ModHooks.SetPlayerIntHook += LocalWrite;
    }

    // Requests sent before a drop may or may not have reached the server. They stay queued, and held
    // deaths and purchases stay held, so a reconnection can resend them under the same identity.
    private void Dropped()
    {
        _replica.Suspend();
        _sent = 0;
        _droppedAt = Time.unscaledTime;
        GameManager.instance?.StartCoroutine(GiveUpLater(_droppedAt));
    }

    private System.Collections.IEnumerator GiveUpLater(float droppedAt)
    {
        while (Time.unscaledTime - droppedAt < ResumeSeconds) yield return null;
        if (_droppedAt == droppedAt && !Connected) GiveUp();
    }

    // Without a session the game must continue alone; its later rejoin starts from the shared wallet.
    private void GiveUp()
    {
        _droppedAt = -1f;
        _replica.Reset();
        _identity = NewIdentity();
        ReleaseAll();
    }

    public bool Resuming => _droppedAt >= 0f;

    private void Hello()
    {
        if (!Resuming) _replica.Reset();
        _droppedAt = -1f;
        _sent = 0;
        PlayerData data = PlayerData.instance;
        // The save already shows the queued gains; a server that seeds from it must not add them twice.
        _sender.SendEvent(PacketId.WalletHello, new WalletHelloPacket
        {
            Geo = Base(data.geo, CurrencyKind.Geo),
            Essence = Base(data.dreamOrbs, CurrencyKind.Essence),
            SpentEssence = Base(data.dreamOrbsSpent, CurrencyKind.SpentEssence),
            Bank = Base(data.bankerBalance, CurrencyKind.Bank),
            Identity = _identity,
            Completed = _replica.Completed,
        });
    }

    private int Base(int shown, CurrencyKind currency) => (int)Math.Max(0, shown - _replica.Pending(currency));

    private static ulong NewIdentity()
    {
        byte[] bytes = Guid.NewGuid().ToByteArray();
        return BitConverter.ToUInt64(bytes, 0) & ~(1UL << 63) | 1;
    }

    public void Request(WalletOperation operation, int amount, Action<WalletReply, int> completed = null)
    {
        PendingWalletRequest request = _replica.Enqueue(operation, CurrencyKind.Geo, amount);
        if (completed != null) _callbacks[request.Sequence] = completed;
        SendNext();
    }

    private void ReleaseAll()
    {
        var waiting = _callbacks.Values.ToList();
        _callbacks.Clear();
        foreach (Action<WalletReply, int> completed in waiting) Invoke(completed, WalletReply.Unavailable, 0);
    }

    private int LocalWrite(string name, int value)
    {
        // While a drop may still resume, gains are queued so the reconnection adds them to the wallet.
        if (!Connected && !Resuming) return value;
        PlayerData data = PlayerData.instance;
        if (NativeWrite?.Invoke(name, value) == true) return data.GetIntInternal(name);
        if (!TryCurrency(name, out CurrencyKind currency)) return value;
        value = Math.Max(0, currency == CurrencyKind.Geo ? Math.Min(SharedWallet.GeoLimit, value) : value);
        long delta = (long)value - data.GetIntInternal(name);
        if (delta == 0) return value;
        int bounded = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, delta));
        _replica.Enqueue(WalletOperation.Change, currency, bounded);
        SendNext();
        return Math.Max(0, value);
    }

    private void Receive(WalletStatePacket packet)
    {
        if (!Connected) return;
        // A server that never saw the queued requests is a new session, not the one that dropped. They
        // belong to a world that no longer exists, and resending them would be rejected forever.
        PendingWalletRequest first = _replica.First;
        if (!_replica.Ready && first != null && packet.Acknowledged + 1 < first.Sequence)
        {
            _replica.Reset();
            ReleaseAll();
        }

        uint completed = _replica.Receive(packet.Revision, packet.Acknowledged,
            new SharedWallet(packet.Geo, packet.Essence, packet.SpentEssence, packet.Bank));
        Apply();
        if (completed != 0 && _callbacks.TryGetValue(completed, out Action<WalletReply, int> waiting))
        {
            _callbacks.Remove(completed);
            Invoke(waiting, packet.Accepted ? WalletReply.Accepted : WalletReply.Declined, packet.Result);
        }

        SendNext();
    }

    private void Invoke(Action<WalletReply, int> callback, WalletReply reply, int result)
    {
        try
        {
            callback(reply, result);
        }
        catch (Exception error)
        {
            _log.Error($"Native payment continuation failed: {error}");
        }
    }

    private void Apply()
    {
        PlayerData data = PlayerData.instance;
        int geo = _replica.Balance(CurrencyKind.Geo);
        int geoGain = geo - data.geo;
        bool changedEssence = data.dreamOrbs != _replica.Balance(CurrencyKind.Essence);
        // Internal writes bypass our hook. HKMP may still save each player's copy, but never decides the balance.
        data.geo = geo;
        data.dreamOrbs = _replica.Balance(CurrencyKind.Essence);
        data.dreamOrbsSpent = _replica.Balance(CurrencyKind.SpentEssence);
        data.bankerBalance = _replica.Balance(CurrencyKind.Bank);
        RefreshGeoCounter(geoGain);
        if (changedEssence) EventRegister.SendEvent("DREAM ORB COLLECT");
    }

    private static void RefreshGeoCounter(int gain)
    {
        GeoCounter counter = HeroController.instance?.geoCounter;
        if (counter == null || gain == 0) return;
        // The native gain path is what reveals the counter on the first geo of a save and plays the "+N" count-up;
        // it only reads the balance, which is already written above.
        if (gain > 0) counter.AddGeo(gain);
        else counter.NewSceneRefresh();
    }

    private void SendNext()
    {
        PendingWalletRequest request = _replica.First;
        if (!Ready || request == null || request.Sequence == _sent) return;
        _sent = request.Sequence;
        _sender.SendEvent(PacketId.WalletRequest, new WalletRequestPacket
        {
            Sequence = request.Sequence,
            Operation = request.Operation,
            Currency = request.Currency,
            Amount = request.Amount,
        });
        _log.Debug($"Wallet request {_sent}: {request.Operation} {request.Currency} {request.Amount}.");
    }

    private static bool TryCurrency(string name, out CurrencyKind kind)
    {
        switch (name)
        {
            case nameof(PlayerData.geo): kind = CurrencyKind.Geo; return true;
            case nameof(PlayerData.dreamOrbs): kind = CurrencyKind.Essence; return true;
            case nameof(PlayerData.dreamOrbsSpent): kind = CurrencyKind.SpentEssence; return true;
            case nameof(PlayerData.bankerBalance): kind = CurrencyKind.Bank; return true;
            default: kind = default; return false;
        }
    }
}
