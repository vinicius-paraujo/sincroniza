using System.Reflection;
using Xunit;

namespace Sincroniza.Core.Tests.HkmpPayloads
{
    // Players connect through tunnels that stall for a few seconds; the shipped HKMP must ride those stalls out.
    public class ConnectionToleranceTests
    {
        private const BindingFlags Constants = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [Fact]
        public void A_silent_connection_survives_thirty_seconds()
        {
            Assert.Equal(30000, Constant("Hkmp.Networking.UdpUpdateManager`2", "ConnectionTimeout"));
        }

        [Fact]
        public void The_handshake_waits_fifteen_seconds()
        {
            Assert.Equal(15000, Constant("Hkmp.Networking.Client.DtlsClient", "DtlsHandshakeTimeoutMillis"));
        }

        private static int Constant(string type, string field) =>
            (int)HkmpPayload.Assembly.GetType(type, true).GetField(field, Constants).GetRawConstantValue();
    }
}
