using System;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Session
{
    /// <summary>
    /// Holds the N announced by the server, so client features read it without asking the server.
    /// </summary>
    public sealed class PlayerCountReceiver
    {
        private readonly ILog _log;
        private readonly LatestOnly _latest = new LatestOnly();

        public PlayerCountReceiver(ILog log)
        {
            _log = log;
        }

        /// <summary>N as last announced by the server; zero while disconnected.</summary>
        public int Count { get; private set; }

        public event Action<int> Changed;

        public void Register(IClientAddonNetworkReceiver<PacketId> receiver, IClientManager clientManager)
        {
            receiver.RegisterPacketHandler<PlayerCountPacket>(PacketId.PlayerCount, packet =>
            {
                if (_latest.Accept(packet.Sequence))
                {
                    Set(packet.Count);
                }
            });
            clientManager.DisconnectEvent += () =>
            {
                _latest.Reset();
                Set(0);
            };
        }

        private void Set(int count)
        {
            if (count == Count)
            {
                return;
            }

            Count = count;
            _log.Info($"Connected players: {count}.");
            Changed?.Invoke(count);
        }
    }
}
