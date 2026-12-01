using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Imitates a lossy link for the rest of the session: incoming datagrams are dropped at random after DTLS has
/// decrypted them, which is what a lost UDP datagram looks like to HKMP. A joining player drops what the server
/// sends, and the host's server drops what the other players send, so the link between them loses packets both
/// ways. The host's own client talks to its server over loopback, which does not lose packets in a real
/// session, so neither side of that link is touched.
/// A later step on the same connection changes the rate instead of adding a second filter, so a scenario can raise
/// the loss, or stop it with zero, and then watch the copies catch up.
/// </summary>
public sealed class PacketLossStep : IStep
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly double _rate;
    private readonly bool _server;

    private readonly bool _loopback;

    /// <param name="loopback">Also drop what the host's own client receives from its server. It never happens in a
    /// real session; it puts the host through the same losses as a joining player, which finds receive defects
    /// with only two copies.</param>
    public PacketLossStep(double percent, bool server, bool loopback = false)
    {
        _rate = percent / 100;
        _server = server;
        _loopback = loopback;
    }

    public string Description => $"drop {_rate:P0} of incoming packets {(_server ? "from the other players" : "from the server")}";

    public void Start()
    {
        object game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
        object dtlsClient = Field(game.GetType().GetField("NetClient", Instance)?.GetValue(game)
                               ?? throw new ScenarioException("HKMP has no NetClient."), "_dtlsClient");
        PacketLossCounter counter = UnityEngine.Object.FindObjectOfType<PacketLossCounter>();
        if (counter == null)
        {
            counter = new GameObject("Debug Packet Loss").AddComponent<PacketLossCounter>();
            UnityEngine.Object.DontDestroyOnLoad(counter.gameObject);
        }

        RoundRecorder.Note("packet-loss", $"{_rate:P0} {(_server ? "server" : "client")}");
        if (!_server || _loopback) Filter(dtlsClient, null, counter);
        if (!_server) return;

        int loopback = ((IPEndPoint)((Socket)Field(dtlsClient, "_socket")).LocalEndPoint).Port;
        object dtlsServer = Field(Field(Field(game, "ServerManager"), "_netServer"), "_dtlsServer");
        Filter(dtlsServer, loopback, counter);
    }

    // The filters already standing between an event and its handlers, by the object that owns the event.
    private static readonly List<LossyEvent> Filters = new List<LossyEvent>();

    private void Filter(object owner, int? loopback, PacketLossCounter counter)
    {
        LossyEvent filter = Filters.FirstOrDefault(existing => ReferenceEquals(existing.Owner, owner));
        if (filter != null)
        {
            filter.Rate = _rate;
            return;
        }

        filter = new LossyEvent(_rate, counter, loopback);
        filter.Wrap(owner, "DataReceivedEvent");
        Filters.Add(filter);
    }

    public StepResult Poll() => StepResult.Succeeded($"dropping {_rate:P0} of incoming packets");

    // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
    private static object Field(object owner, string name)
    {
        for (Type type = owner.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Instance);
            if (field != null) return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {type.Name}.{name} is not set.");
        }

        throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
    }

    /// <summary>
    /// Stands between a receive event and its handlers. The event's delegate type uses HKMP's internal classes,
    /// so the wrapper takes plain objects and is bound to that type, which delegate contravariance allows.
    /// </summary>
    private sealed class LossyEvent
    {
        private readonly PacketLossCounter _counter;
        private readonly int? _loopback;
        private readonly System.Random _random = new System.Random();
        private Delegate _original;

        // Read by the receive threads and changed by later steps; a stale read only drops one packet more or less.
        private volatile float _rateValue;

        public double Rate
        {
            get => _rateValue;
            set => _rateValue = (float)value;
        }

        public object Owner { get; private set; }

        public LossyEvent(double rate, PacketLossCounter counter, int? loopback)
        {
            Rate = rate;
            _counter = counter;
            _loopback = loopback;
        }

        public void Wrap(object owner, string name)
        {
            Owner = owner;
            FieldInfo field = owner.GetType().GetField(name, Instance) ?? throw new ScenarioException($"HKMP has no event {name}.");
            _original = (Delegate)field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {name} has no handler.");
            string method = _loopback == null ? nameof(OnClientData) : nameof(OnServerData);
            field.SetValue(owner, Delegate.CreateDelegate(field.FieldType, this, GetType().GetMethod(method, Instance)));
        }

        private void OnClientData(byte[] buffer, int length)
        {
            if (Drop()) return;
            _original.DynamicInvoke(buffer, length);
        }

        private void OnServerData(object client, byte[] buffer, int length)
        {
            var endPoint = (IPEndPoint)client.GetType().GetProperty("EndPoint", Instance)?.GetValue(client, null);
            if (endPoint?.Port != _loopback && Drop()) return;
            _original.DynamicInvoke(client, buffer, length);
        }

        private bool Drop()
        {
            bool drop;
            // Receive loops run on their own threads and share one generator per event.
            lock (_random) drop = _random.NextDouble() < Rate;
            _counter.Count(drop);
            return drop;
        }
    }
}

/// <summary>Writes how many packets were dropped every ten seconds, so session logs show the loss that applied.</summary>
public sealed class PacketLossCounter : MonoBehaviour
{
    private int _seen, _dropped;
    private float _next;

    public void Count(bool dropped)
    {
        lock (this)
        {
            _seen++;
            if (dropped) _dropped++;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 10;
        int seen, dropped;
        lock (this)
        {
            seen = _seen;
            dropped = _dropped;
            _seen = _dropped = 0;
        }

        if (seen > 0) Modding.Logger.Log($"[Sincroniza Debug] Packet loss: dropped {dropped} of {seen} incoming packets.");
    }
}
