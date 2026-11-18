using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Imitates a lossy link for the rest of the session: incoming datagrams are dropped at random after DTLS has
    /// decrypted them, which is what a lost UDP datagram looks like to HKMP. A joining player drops what the server
    /// sends, and the host's server drops what the other players send, so the link between them loses packets both
    /// ways. The host's own client talks to its server over loopback, which does not lose packets in a real
    /// session, so neither side of that link is touched.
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
            var game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
            var dtlsClient = Field(game.GetType().GetField("NetClient", Instance)?.GetValue(game)
                                   ?? throw new ScenarioException("HKMP has no NetClient."), "_dtlsClient");
            var counter = new GameObject("Debug Packet Loss").AddComponent<PacketLossCounter>();
            UnityEngine.Object.DontDestroyOnLoad(counter.gameObject);

            if (!_server || _loopback) new LossyEvent(_rate, counter, null).Wrap(dtlsClient, "DataReceivedEvent");
            if (!_server) return;

            var loopback = ((IPEndPoint)((Socket)Field(dtlsClient, "_socket")).LocalEndPoint).Port;
            var dtlsServer = Field(Field(Field(game, "ServerManager"), "_netServer"), "_dtlsServer");
            new LossyEvent(_rate, counter, loopback).Wrap(dtlsServer, "DataReceivedEvent");
        }

        public StepResult Poll() => StepResult.Succeeded($"dropping {_rate:P0} of incoming packets");

        // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
        private static object Field(object owner, string name)
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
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
            private readonly double _rate;
            private readonly PacketLossCounter _counter;
            private readonly int? _loopback;
            private readonly System.Random _random = new System.Random();
            private Delegate _original;

            public LossyEvent(double rate, PacketLossCounter counter, int? loopback)
            {
                _rate = rate;
                _counter = counter;
                _loopback = loopback;
            }

            public void Wrap(object owner, string name)
            {
                var field = owner.GetType().GetField(name, Instance) ?? throw new ScenarioException($"HKMP has no event {name}.");
                _original = (Delegate)field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {name} has no handler.");
                var method = _loopback == null ? nameof(OnClientData) : nameof(OnServerData);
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
                lock (_random) drop = _random.NextDouble() < _rate;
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
}
