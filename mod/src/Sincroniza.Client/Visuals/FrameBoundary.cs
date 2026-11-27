using System;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Client.Visuals;

/// <summary>An owner of visuals state that the boundary can return to its initial state.</summary>
internal interface IVisualOwner
{
    string Name { get; }
    string StateName { get; }

    /// <summary>Discards everything the owner holds, so its next work rebuilds from the sources.</summary>
    void Reset();
}

/// <summary>
/// The border between the game and the visuals: every frame, every menu click and every received state runs here. An
/// exception is logged with its owner and state, and the owner starts over; no owner goes on from a partial state.
/// </summary>
internal sealed class FrameBoundary
{
    private readonly FailureCounter _failures = new FailureCounter();
    private readonly VisualTrace _trace;

    public FrameBoundary(VisualTrace trace) => _trace = trace;

    public void Run(IVisualOwner owner, Action work)
    {
        try
        {
            work();
        }
        catch (Exception error)
        {
            // This is the edge with the game: any exception is caught, logged and answered with a rebuild.
            int total = _failures.Record(owner.Name, error.GetType().FullName + " " + error.TargetSite);
            if (total >= 0) _trace.Failure(owner.Name, owner.StateName, error, total);
            Reset(owner);
        }
    }

    private void Reset(IVisualOwner owner)
    {
        try
        {
            owner.Reset();
        }
        catch (Exception error)
        {
            _trace.ResetFailed(owner.Name, error);
        }
    }
}
