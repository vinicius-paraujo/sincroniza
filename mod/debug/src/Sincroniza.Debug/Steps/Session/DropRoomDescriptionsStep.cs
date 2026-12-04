using System;
using System.Reflection;
using Modding;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Imitates descriptions of a room that never arrive: the client throws away the next room descriptions it receives
/// before they are applied, as if they were lost on the way. The client must notice the missing description and ask
/// the server for it again. The step only arms the loss and finishes at once; the loss ends by itself after the given
/// number of descriptions.
/// </summary>
public sealed class DropRoomDescriptionsStep : IStep
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Hook s_hook;
    private static int s_left;

    private readonly int _count;

    public DropRoomDescriptionsStep(int count) => _count = count;

    public string Description => $"lose the next {_count} room description(s)";

    public void Start()
    {
        s_hook?.Dispose();
        System.Threading.Interlocked.Exchange(ref s_left, _count);

        object game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
        object clientManager = game.GetType().GetField("ClientManager", Instance)?.GetValue(game)
                               ?? throw new ScenarioException("HKMP has no client manager.");
        MethodInfo handler = clientManager.GetType().GetMethod("OnPlayerAlreadyInScene", Instance)
                             ?? throw new ScenarioException("HKMP's ClientManager has no OnPlayerAlreadyInScene.");
        s_hook = new Hook(handler, typeof(DropRoomDescriptionsStep).GetMethod(nameof(Handle), BindingFlags.Static | BindingFlags.NonPublic));
    }

    public StepResult Poll() => StepResult.Succeeded($"the next {_count} room description(s) will be lost");

    private static void Handle(Action<object, object> original, object clientManager, object description)
    {
        if (System.Threading.Interlocked.Decrement(ref s_left) >= 0)
        {
            return;
        }

        original(clientManager, description);
    }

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
