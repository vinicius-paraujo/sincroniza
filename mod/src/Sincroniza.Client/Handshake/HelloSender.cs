using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Handshake
{
    /// <summary>
    /// Tells the server the full client version as soon as the connection is established.
    /// </summary>
    public sealed class HelloSender
    {
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;

        public HelloSender(IClientAddonNetworkSender<PacketId> sender, ILog log)
        {
            _sender = sender;
            _log = log;
        }

        public void Register(IClientManager clientManager)
        {
            clientManager.ConnectEvent += Send;
        }

        private void Send()
        {
            _sender.SendSingleData(PacketId.Hello, new HelloPacket { Version = ModVersion.Current.ToString() });
            _log.Info($"Sent version {ModVersion.Current} to the server.");
        }
    }
}
