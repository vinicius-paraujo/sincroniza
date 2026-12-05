using System;
using System.Linq;
using HutongGames.PlayMaker;
using Sincroniza.Core.Collection;

namespace Sincroniza.Client.Collection;

/// <summary>
/// A state of one of the game's machines that changes a shared counter as it is entered: a relic or key picked up,
/// a notch bought, a key turned in a door, an egg paid. The transitions into the state wait for the server, which
/// applies the change and answers with the counters just before it.
/// </summary>
internal sealed class CounterSite
{
    private CounterSite(string fsmName, string state, Func<PlayMakerFSM, CounterChange> change, string scene = null,
        string owner = null, bool worldWide = false, Func<CounterChange, string> refused = null, string keysVariable = null,
        string[] runningStates = null)
    {
        FsmName = fsmName; State = state; ChangeOf = change; Scene = scene; Owner = owner; WorldWide = worldWide;
        RefusedState = refused; KeysVariable = keysVariable; RunningStates = runningStates ?? new[] { state };
    }

    public string FsmName { get; }
    /// <summary>The state whose actions write the counter.</summary>
    public string State { get; }
    /// <summary>The room and object of a machine whose name many objects share; null when the name alone is enough.</summary>
    public string Scene { get; }
    public string Owner { get; }
    /// <summary>The change this state makes, read from the machine as the state is reached; null when it makes none.</summary>
    public Func<PlayMakerFSM, CounterChange> ChangeOf { get; }
    /// <summary>
    /// The change belongs to the place rather than to the player, as a door opened or a reward handed out: two
    /// players reaching it together are given one change.
    /// </summary>
    public bool WorldWide { get; }
    /// <summary>Where a refused spend goes: the game's own path for a player without the item.</summary>
    public Func<CounterChange, string> RefusedState { get; }
    /// <summary>A variable of the machine holding the keys it read earlier and writes back, less the one it uses.</summary>
    public string KeysVariable { get; }
    /// <summary>The states the change runs through, during which updates from the server must wait.</summary>
    public string[] RunningStates { get; }

    public bool Matches(PlayMakerFSM fsm) => fsm.FsmName == FsmName
        && (Scene == null || (fsm.gameObject.scene.name == Scene && fsm.gameObject.name == Owner));

    private static Func<PlayMakerFSM, CounterChange> Gain(CounterField field) =>
        _ => new CounterChange(CounterOperation.Gain, field);

    private static Func<PlayMakerFSM, CounterChange> Spend(CounterField field) =>
        _ => new CounterChange(CounterOperation.Spend, field);

    // The smith's first upgrade takes no ore; the variable is negative, as the game adds it.
    private static CounterChange Ore(PlayMakerFSM fsm)
    {
        int amount = -(fsm.FsmVariables.FindFsmInt("Ore Decrement")?.Value ?? 0);
        return amount <= 0 ? null : new CounterChange(CounterOperation.Spend, CounterField.Ore, amount);
    }

    private static CounterChange Sale(PlayMakerFSM fsm)
    {
        string relic = fsm.FsmVariables.FindFsmString("PD Relic Int")?.Value;
        return CounterValues.TryParse(relic, out CounterField field) && field >= CounterField.Trinket1 && field <= CounterField.Trinket4
            ? new CounterChange(CounterOperation.RelicSale, field)
            : null;
    }

    private static Func<CounterChange, string> To(string state) => _ => state;

    public static readonly CounterSite[] All =
    {
        // Items lying in the world, already granted to this copy as item sources.
        new CounterSite("Shiny Control", "Trink 1", Gain(CounterField.Trinket1)),
        new CounterSite("Shiny Control", "Trink 2", Gain(CounterField.Trinket2)),
        new CounterSite("Shiny Control", "Trink 3", Gain(CounterField.Trinket3)),
        new CounterSite("Shiny Control", "Trink 4", Gain(CounterField.Trinket4)),
        new CounterSite("Shiny Control", "Simple Key", Gain(CounterField.SimpleKeys)),
        new CounterSite("Shiny Control", "Egg", Gain(CounterField.RancidEggs)),
        new CounterSite("Shiny Control", "Ore", Gain(CounterField.Ore)),
        new CounterSite("Shiny Control", "Notch", Gain(CounterField.CharmSlots)),
        // Shops, once the purchase itself was granted.
        new CounterSite("Confirm Control", "Notch Up", Gain(CounterField.CharmSlots)),
        new CounterSite("Confirm Control", "Increment Keys", Gain(CounterField.SimpleKeys)),
        new CounterSite("Confirm Control", "Increment Eggs", Gain(CounterField.RancidEggs)),
        // Lemm buys relics; the count of relics sold is written by another of his machines right after.
        new CounterSite("Confirm Control", "Sell Item", Sale, refused: To("Reset"),
            runningStates: new[] { "Sell Item", "Bob", "Thankyou", "Particles", "Thank Fade", "Special Type?" }),
        // The seer's rewards, each handed out once.
        new CounterSite("Conversation Control", "Get Relic2", Gain(CounterField.Trinket2), "RestingGrounds_07", "Dream Moth", true),
        new CounterSite("Conversation Control", "Get Relic4", Gain(CounterField.Trinket4), "RestingGrounds_07", "Dream Moth", true),
        new CounterSite("Conversation Control", "Get Ore", Gain(CounterField.Ore), "RestingGrounds_07", "Dream Moth", true),
        // Locked doors, each opened once with one key.
        new CounterSite("Conversation Control", "Activate", Spend(CounterField.SimpleKeys), "Town", "Jiji Door", true, To("Box Up")),
        new CounterSite("Conversation Control", "Activate", Spend(CounterField.SimpleKeys), "Ruins1_05b", "Waterways Machine", true,
            To("Box Up"), "Simple Keys"),
        new CounterSite("Conversation Control", "Open", Spend(CounterField.SimpleKeys), "Ruins2_04", "Inspect", true,
            To("Box Up"), "Simple Keys"),
        // Eggs and ore paid to characters.
        new CounterSite("Conversation Control", "Transaction", Spend(CounterField.RancidEggs), "Room_Jinn", "Jinn NPC",
            refused: To("No Egg")),
        new CounterSite("Conversation Control", "Yes", Spend(CounterField.RancidEggs), "Room_Ouiji", "Jiji NPC",
            refused: To("No Eggs")),
        new CounterSite("Conversation Control", "Take Ore", Ore, "Room_nailsmith", "Nailsmith",
            refused: change => "Not Enough " + (change.Amount + 1)),
    };

    public static CounterSite[] For(PlayMakerFSM fsm) => All.Where(site => site.Matches(fsm)).ToArray();
}
