using System;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Handshake
{
    /// <summary>
    /// Records the full version of each client that joins and signals that the client can receive data.
    /// </summary>
    public sealed class HelloReceiver
    {
        private readonly ILog _log;

        public HelloReceiver(ILog log)
        {
            _log = log;
        }

        /// <summary>Raised with the player's id once a compatible client has said hello.</summary>
        public event Action<ushort> ClientReady;

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<HelloPacket>(PacketId.Hello, OnHello);
        }

        private void OnHello(ushort playerId, HelloPacket packet)
        {
            if (!SemanticVersion.TryParse(packet.Version, out var version))
            {
                _log.Warn($"Player {playerId} sent an unreadable version.");
                return;
            }

            // HKMP already rejects other major versions; a mismatch here means the reported version is wrong.
            if (!ModVersion.Current.IsCompatibleWith(version))
            {
                _log.Error($"Player {playerId} runs incompatible version {version}.");
                return;
            }

            _log.Info($"Player {playerId} runs version {version}.");
            ClientReady?.Invoke(playerId);
        }
    }
}
