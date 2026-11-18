using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.Benches;
using Sincroniza.Debug.Core;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class DelaySeatRepliesStep : IStep
    {
        private readonly float _seconds;
        public DelaySeatRepliesStep(float seconds) => _seconds = seconds;
        public string Description => $"delay the next seat assignment by {_seconds} seconds";
        public void Start()
        {
            var host = new GameObject("Debug Delayed Seat Replies");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<DelayedSeatReplies>().Begin(_seconds);
        }
        public StepResult Poll() => StepResult.Succeeded();
    }

    public sealed class DelayedSeatReplies : MonoBehaviour
    {
        private readonly List<Action> _replies = new List<Action>();
        private Hook _hook;
        private float _seconds;
        private float _until;
        public void Begin(float seconds)
        {
            _seconds = seconds;
            // The registered callback, rather than Answer, also preserves its check for an expired request.
            var handler = typeof(SeatRequester).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(method => method.GetParameters().Length == 1 && method.GetParameters()[0].ParameterType == typeof(SeatAssignedPacket));
            _hook = new Hook(handler, (Action<Action<SeatRequester, SeatAssignedPacket>, SeatRequester, SeatAssignedPacket>)Receive);
        }
        private void Receive(Action<SeatRequester, SeatAssignedPacket> original, SeatRequester client, SeatAssignedPacket packet)
        {
            if (_replies.Count == 0) _until = Time.unscaledTime + _seconds;
            _replies.Add(() => original(client, packet));
        }
        private void Update()
        {
            if (_replies.Count == 0 || Time.unscaledTime < _until) return;
            try { foreach (var reply in _replies) reply(); }
            finally
            {
                _replies.Clear();
                _hook.Dispose(); _hook = null;
                Destroy(gameObject);
            }
        }
        private void OnDestroy() => _hook?.Dispose();
    }
}
