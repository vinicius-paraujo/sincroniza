using System;
using System.Net.Sockets;
using System.Reflection;
using Hkmp.Api.Client;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Makes the next connection attempt of this game's client fail on its socket, as a local network fault would.
/// Only that attempt fails; the one after it runs as usual.
/// </summary>
public sealed class FailNextConnectionStep : IStep
{
    private static Hook s_hook;

    public string Description => "make the next connection attempt fail";

    public void Start()
    {
        s_hook?.Dispose();
        MethodInfo connect = typeof(IClientManager).Assembly.GetType("Hkmp.Networking.Client.DtlsClient", true)
            .GetMethod("Connect", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string), typeof(int) }, null)
            ?? throw new ScenarioException("HKMP's DtlsClient has no Connect(string, int).");
        s_hook = new Hook(connect, typeof(FailNextConnectionStep).GetMethod(nameof(Fail), BindingFlags.Static | BindingFlags.NonPublic));
    }

    public StepResult Poll() => StepResult.Succeeded("armed");

    private static void Fail(Action<object, string, int> original, object client, string address, int port)
    {
        // The hook is undone from another thread than the one it runs on, after this attempt.
        Hook hook = s_hook;
        s_hook = null;
        if (hook == null)
        {
            original(client, address, port);
            return;
        }

        System.Threading.ThreadPool.QueueUserWorkItem(_ => hook.Dispose());
        throw new SocketException((int)SocketError.NetworkUnreachable);
    }
}
