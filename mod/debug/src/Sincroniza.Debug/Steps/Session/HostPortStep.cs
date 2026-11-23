using System.Net;
using System.Net.Sockets;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Holds the port that hosting would open, as another program on the player's machine would, or lets it go. The
/// socket lives in this game, so the case needs nothing from the machine around it.
/// </summary>
public sealed class HostPortStep : IStep
{
    private static Socket s_occupant;
    private readonly bool _occupy;

    public HostPortStep(bool occupy)
    {
        _occupy = occupy;
    }

    public string Description => _occupy ? "occupy the hosting port" : "release the hosting port";

    public void Start()
    {
        s_occupant?.Close();
        s_occupant = null;
        if (!_occupy) return;

        int port = HkmpMenu.Find().HostPort;
        s_occupant = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
        s_occupant.Bind(new IPEndPoint(IPAddress.Any, port));
    }

    public StepResult Poll() => StepResult.Succeeded(_occupy ? $"port {((IPEndPoint)s_occupant.LocalEndPoint).Port} held" : "port free");
}
