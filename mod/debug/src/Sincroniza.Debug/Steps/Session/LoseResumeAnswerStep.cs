using System;
using System.Reflection;
using Modding;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Imitates a link that dies right after the client asked to take its session back: the server receives the
/// request and accepts it, but its answer never arrives, and the client falls silent on that connection soon after.
/// The client then gives up on the attempt and schedules another; the step delays that retry by the given time, so
/// the server's drop deadline passes first and the retry enters as a new player, as it did for players over a
/// stalling tunnel. Only the first attempt after the step starts is affected. The step waits until the retry is
/// scheduled.
/// </summary>
public sealed class LoseResumeAnswerStep : IStep
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // The server needs a moment to receive the request before the client goes quiet on this connection.
    private const float QuietAfterSeconds = 1f;

    private static Hook s_hook;
    private static volatile bool s_lost;

    private readonly float _retryDelay;
    private float _lostAt = -1f;
    private bool _quiet;

    public LoseResumeAnswerStep(float retryDelay) => _retryDelay = retryDelay;

    public string Description => $"lose the answer to the next resumption and delay the retry by {_retryDelay} s";

    public void Start()
    {
        s_hook?.Dispose();
        s_lost = false;
        MethodInfo send = NetClient().GetType().GetMethod("SendClientInfo", Instance)
                          ?? throw new ScenarioException("HKMP's NetClient has no SendClientInfo.");
        s_hook = new Hook(send, typeof(LoseResumeAnswerStep).GetMethod(nameof(Send), BindingFlags.Static | BindingFlags.NonPublic));
    }

    public StepResult Poll()
    {
        if (!s_lost) return StepResult.Waiting("waiting for an attempt to take the session back");
        if (_lostAt < 0f) _lostAt = Time.unscaledTime;

        if (!_quiet)
        {
            if (Time.unscaledTime - _lostAt < QuietAfterSeconds) return StepResult.Waiting("request sent, answer dropped");
            Call(Field(UpdateManager(), "_sendTimer"), "Stop");
            _quiet = true;
        }

        object connection = Field(NetClient(), "_connection");
        FieldInfo retryAt = connection.GetType().GetField("_retryAt", Instance)
                            ?? throw new ScenarioException("HKMP's ClientConnection has no _retryAt.");
        if (!(retryAt.GetValue(connection) is TimeSpan retry)) return StepResult.Waiting("silent, waiting for the attempt to time out");

        retryAt.SetValue(connection, retry + TimeSpan.FromSeconds(_retryDelay));
        return StepResult.Succeeded($"answer lost, retry delayed by {_retryDelay} s");
    }

    private static void Send(Action<object, byte[]> original, object netClient, byte[] sessionToken)
    {
        Hook hook = s_hook;
        bool resuming = netClient.GetType().GetProperty("State", Instance)?.GetValue(netClient, null)?.ToString() == "Resuming";
        if (hook == null || !resuming)
        {
            original(netClient, sessionToken);
            return;
        }

        // Everything this connection receives from now on is lost, the server's answer included.
        object dtlsClient = Field(netClient, "_dtlsClient");
        FieldInfo received = dtlsClient.GetType().GetField("DataReceivedEvent", Instance)
                             ?? throw new ScenarioException("HKMP's DtlsClient has no DataReceivedEvent field.");
        received.SetValue(dtlsClient, null);

        s_hook = null;
        // The hook is undone from another thread than the one it runs on.
        System.Threading.ThreadPool.QueueUserWorkItem(_ => hook.Dispose());
        original(netClient, sessionToken);
        s_lost = true;
    }

    private static object NetClient()
    {
        object game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
        return game.GetType().GetField("NetClient", Instance)?.GetValue(game)
               ?? throw new ScenarioException("HKMP has no NetClient.");
    }

    private static object UpdateManager() =>
        NetClient().GetType().GetProperty("UpdateManager", Instance)?.GetValue(NetClient(), null)
        ?? throw new ScenarioException("HKMP's NetClient has no UpdateManager.");

    private static void Call(object target, string method)
    {
        MethodInfo info = target.GetType().GetMethod(method, Instance)
                          ?? throw new ScenarioException($"HKMP's {target.GetType().Name} has no {method}.");
        info.Invoke(target, null);
    }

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
}
