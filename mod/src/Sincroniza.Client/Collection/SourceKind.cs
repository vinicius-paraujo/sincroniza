using System.Collections.Generic;

namespace Sincroniza.Client.Collection;

/// <summary>
/// How one of the game's item state machines takes part in a shared pickup: the transition where it commits to
/// the pickup, where it goes when the item leaves the room, and the states in which the item can still be taken.
/// </summary>
internal sealed class SourceKind
{
    private SourceKind(string fsmName, string commitFrom, string[] commitEvents, string rearm, string removal,
        string[] available, string[] loading, string guard = null)
    {
        Guard = guard;
        FsmName = fsmName; CommitFrom = commitFrom; CommitEvents = commitEvents; Rearm = rearm; Removal = removal;
        Available = new HashSet<string>(available); Loading = new HashSet<string>(loading);
    }

    public string FsmName { get; }
    /// <summary>The state whose transitions lead to the first write of the pickup.</summary>
    public string CommitFrom { get; }
    public string[] CommitEvents { get; }
    /// <summary>Where an unanswered request returns, with the item still in the room.</summary>
    public string Rearm { get; }
    /// <summary>The game's own state for an item already taken, as when the room loads.</summary>
    public string Removal { get; }
    /// <summary>States in which the item is in the room and nothing of the pickup has happened.</summary>
    public HashSet<string> Available { get; }
    /// <summary>States before the machine reads whether the item was taken; they need only the flag.</summary>
    public HashSet<string> Loading { get; }
    /// <summary>
    /// A boolean the pickup state tests before writing anything, cancelling the pickup when false. A request made
    /// with it false would take the source for a pickup that then does not happen.
    /// </summary>
    public string Guard { get; }
    /// <summary>Whether the pickup kneels the hero for inspection, which must end before the item goes.</summary>
    public bool Inspects => FsmName == "Shiny Control";

    public static readonly SourceKind[] All =
    {
        // Mask shard and vessel fragment: the hero keeps control until the pickup state.
        new SourceKind("Heart Container Control", "Pickup Disabled?", new[] { "FALSE", "FINISHED" }, "Idle", "Activated",
            new[] { "Idle", "Pickup Disabled?", "Sprite 1", "Sprite 2", "Sprite 3", "Appear Check", "Appear Cloud", "Trail", "Appear", "Appear Pause" },
            new[] { "Pause", "Init" }),
        new SourceKind("Vessel Fragment Control", "Pickup Disabled?", new[] { "FALSE", "FINISHED" }, "Idle", "Activated",
            new[] { "Idle", "Pickup Disabled?", "Appear Check", "Appear Cloud", "Trail", "Appear", "Appear Pause" },
            new[] { "Pause", "Init" }),
        // Shiny items: the kneel before the pickup can still return to Idle when the hero is hit, and writes nothing.
        new SourceKind("Shiny Control", "Hero Down", new[] { "FINISHED" }, "Idle", "Destroy",
            new[] { "Idle", "Hero Down", "Fling?", "Fling L", "Fling R", "Slug Fling", "Fling Grub", "Fling Bubble", "In Air", "Land" },
            new[] { "Pause", "Init", "PD Bool?" }),
        // Grub jars: the freed state shows the grub already out, as for a room loaded after the rescue.
        new SourceKind("Bottle Control", "Idle", new[] { "NAIL HIT" }, "Idle", "Activate",
            new[] { "Idle", "Return Pause" },
            new[] { "Pause", "Init" }, guard: "Hero Range"),
    };
}
