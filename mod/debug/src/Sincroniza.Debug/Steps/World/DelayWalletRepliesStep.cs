using System;
using System.Collections.Generic;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.Currency;
using Sincroniza.Debug.Core;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class DelayWalletRepliesStep : IStep
    {
        private readonly float _seconds;
        private readonly bool _disconnect;
        public DelayWalletRepliesStep(float seconds, bool disconnect) { _seconds = seconds; _disconnect = disconnect; }
        public string Description => $"delay wallet replies for {_seconds} s while other packets keep flowing{(_disconnect ? "; disconnect before delivery" : "")}";
        public void Start()
        {
            var host = new GameObject("Debug Delayed Wallet Replies");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<DelayedWalletReplies>().StartDelay(_seconds, _disconnect);
        }
        public StepResult Poll() => StepResult.Succeeded("wallet replies buffered; transport remains active");
    }

    public sealed class DelayedWalletReplies : MonoBehaviour
    {
        private readonly List<Action> _replies = new List<Action>();
        private Hook _hook;
        private float _until;
        private bool _disconnect;

        public void StartDelay(float seconds, bool disconnect)
        {
            _until = Time.unscaledTime + seconds;
            _disconnect = disconnect;
            // Delaying only the wallet avoids a transport reconnect resetting the defect under test.
            var method = typeof(WalletClient).GetMethod("Receive", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new ScenarioException("Wallet reply handler not found.");
            _hook = new Hook(method, (Action<Action<WalletClient, WalletStatePacket>, WalletClient, WalletStatePacket>)Receive);
        }

        private void Receive(Action<WalletClient, WalletStatePacket> original, WalletClient client, WalletStatePacket packet) =>
            _replies.Add(() => original(client, packet));

        private void Update()
        {
            if (Time.unscaledTime < _until) return;
            try
            {
                if (_disconnect) HkmpMenu.Find().ClientManager.Disconnect();
                // The original trampoline remains valid until every buffered reply has been delivered.
                else foreach (var reply in _replies) reply();
            }
            finally
            {
                _replies.Clear();
                _hook.Dispose();
                _hook = null;
                Destroy(gameObject);
            }
        }

        private void OnDestroy() => _hook?.Dispose();
    }
}
