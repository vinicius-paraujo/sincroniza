namespace Sincroniza.Client.StateMachines;

/// <summary>
/// Resolves the serialized references of a machine's states and actions without replacing the machine.
/// </summary>
/// <remarks>
/// A machine made from a template is replaced by a fresh copy of the template when the component preprocesses
/// itself. The game already started the component, so the copy never starts: it stays without a state and fails
/// every frame, and the enemy that owns it stands still. Such a machine is preprocessed in place instead.
/// </remarks>
public static class MachinePreprocessing
{
    public static void EnsurePreprocessed(PlayMakerFSM fsm)
    {
        if (fsm.Fsm.Preprocessed) return;
        if (fsm.FsmTemplate != null) fsm.Fsm.Preprocess(fsm);
        else fsm.Preprocess();
    }
}
