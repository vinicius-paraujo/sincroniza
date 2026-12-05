using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Collection;

/// <summary>A change the server applies to the shared counters on behalf of one copy of the game.</summary>
public enum CounterOperation
{
    /// <summary>One mask shard; four make a new mask.</summary>
    MaskShard = 0,
    /// <summary>One vessel fragment; three make a new soul vessel.</summary>
    VesselFragment = 1,
    /// <summary>One rescued grub.</summary>
    Grub = 2,
    /// <summary>The next reward of the grub father, given only while rescued grubs outnumber the rewards.</summary>
    GrubReward = 3,
    /// <summary>Adds an amount to one counter.</summary>
    Gain = 4,
    /// <summary>Takes an amount from one counter, refused when the counter holds less.</summary>
    Spend = 5,
    /// <summary>Sells one relic of a kind: one fewer held, one more sold. Refused when none is held.</summary>
    RelicSale = 6,
}

/// <summary>The counters the server decides for the whole world, named as the game's own save fields.</summary>
public enum CounterField
{
    HeartPieces, MaxHealthBase, VesselFragments, MPReserveMax, GrubsCollected, GrubRewards,
    Trinket1, Trinket2, Trinket3, Trinket4, SoldTrinket1, SoldTrinket2, SoldTrinket3, SoldTrinket4,
    SimpleKeys, RancidEggs, Ore, CharmSlots,
}

/// <summary>The values of the counters the server decides for the whole world.</summary>
public sealed class CounterValues
{
    // The game's own rules: four shards fuse into a mask, three fragments into a vessel of 33 soul.
    public const int ShardsPerMask = 4;
    public const int FragmentsPerVessel = 3;
    public const int SoulPerVessel = 33;

    /// <summary>Every counter, in the order they travel on the network.</summary>
    public static readonly CounterField[] Fields = (CounterField[])Enum.GetValues(typeof(CounterField));

    private int[] _values = new int[Fields.Length];

    /// <summary>The game's save field that holds a counter.</summary>
    public static string SaveName(CounterField field)
    {
        string name = field.ToString();
        // The game spells this one in capitals.
        return field == CounterField.MPReserveMax ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    /// <summary>The counter saved under a game field name, if it is one of these.</summary>
    public static bool TryParse(string saveName, out CounterField field)
    {
        foreach (CounterField candidate in Fields)
        {
            if (SaveName(candidate) != saveName) continue;
            field = candidate;
            return true;
        }
        field = default;
        return false;
    }

    public int this[CounterField field]
    {
        get => _values[(int)field];
        set => _values[(int)field] = value;
    }

    public int HeartPieces { get => this[CounterField.HeartPieces]; set => this[CounterField.HeartPieces] = value; }
    public int MaxHealthBase { get => this[CounterField.MaxHealthBase]; set => this[CounterField.MaxHealthBase] = value; }
    public int VesselFragments { get => this[CounterField.VesselFragments]; set => this[CounterField.VesselFragments] = value; }
    public int MPReserveMax { get => this[CounterField.MPReserveMax]; set => this[CounterField.MPReserveMax] = value; }
    public int GrubsCollected { get => this[CounterField.GrubsCollected]; set => this[CounterField.GrubsCollected] = value; }
    public int GrubRewards { get => this[CounterField.GrubRewards]; set => this[CounterField.GrubRewards] = value; }

    public CounterValues Copy() => new CounterValues { _values = (int[])_values.Clone() };
}

/// <summary>One change asked of the shared counters.</summary>
public sealed class CounterChange
{
    public CounterChange(CounterOperation operation, CounterField field = CounterField.HeartPieces, int amount = 1)
    {
        Operation = operation; Field = field; Amount = amount;
    }

    public CounterOperation Operation { get; }
    /// <summary>The counter of a gain or a spend; for a relic sale, the relics held of the kind sold.</summary>
    public CounterField Field { get; }
    public int Amount { get; }

    public override string ToString() => Operation switch
    {
        CounterOperation.Gain or CounterOperation.Spend => $"{Operation} {Amount} {CounterValues.SaveName(Field)}",
        CounterOperation.RelicSale => $"{Operation} {CounterValues.SaveName(Field)}",
        _ => Operation.ToString(),
    };
}

/// <summary>What the server did with one requested gain.</summary>
public sealed class CounterResult
{
    public CounterResult(bool accepted, CounterValues before, uint version)
    {
        Accepted = accepted;
        Before = before;
        Version = version;
    }

    /// <summary>False for a grub father reward with nothing left to give, or a spend the counters cannot cover.</summary>
    public bool Accepted { get; }

    /// <summary>
    /// The counters just before this gain. The copy that asked writes them back and lets the game add the gain itself,
    /// so its own panels show the result decided here.
    /// </summary>
    public CounterValues Before { get; }

    /// <summary>The version of the counters once this gain was applied.</summary>
    public uint Version { get; }
}

/// <summary>
/// The counters whose gains must never be lost or counted twice, however many copies gain them at once. Each copy
/// reads, adds and writes in its own game; two copies doing so together lose one of the gains, and two copies near a
/// full mask may both complete it. Here each gain is applied once, in the order the requests arrive, and the limits
/// (a full mask, a full vessel, the last reward) are decided on the current values.
/// </summary>
public sealed class SharedCounters
{
    private readonly Dictionary<string, CounterResult> _applied = new Dictionary<string, CounterResult>();
    private CounterValues _values;

    public SharedCounters(CounterValues initial)
    {
        _values = initial?.Copy() ?? throw new ArgumentNullException(nameof(initial));
    }

    public CounterValues Current => _values.Copy();

    /// <summary>Grows by one with every change, so a copy can tell an older update from a newer one.</summary>
    public uint Version { get; private set; }

    /// <param name="operationId">
    /// Names this gain once: the item source for a pickup, or the player and a sequence number otherwise. A change
    /// made and asked again, after a lost answer or by a second player at the same place, gets the first answer
    /// again and changes nothing. A refused change is decided anew each time.
    /// </param>
    public CounterResult Apply(string operationId, CounterOperation operation) =>
        Apply(operationId, new CounterChange(operation));

    /// <inheritdoc cref="Apply(string, CounterOperation)"/>
    public CounterResult Apply(string operationId, CounterChange change)
    {
        if (change == null) throw new ArgumentNullException(nameof(change));
        CounterOperation operation = change.Operation;
        if (string.IsNullOrEmpty(operationId)) throw new ArgumentException("A gain needs an identifier.", nameof(operationId));
        if (_applied.TryGetValue(operationId, out CounterResult earlier)) return earlier;

        CounterValues before = _values.Copy();
        CounterValues after = _values.Copy();
        bool accepted = true;
        switch (operation)
        {
            case CounterOperation.MaskShard:
                after.HeartPieces++;
                if (after.HeartPieces >= CounterValues.ShardsPerMask)
                {
                    after.HeartPieces = 0;
                    after.MaxHealthBase++;
                }
                break;
            case CounterOperation.VesselFragment:
                after.VesselFragments++;
                if (after.VesselFragments >= CounterValues.FragmentsPerVessel)
                {
                    after.VesselFragments = 0;
                    after.MPReserveMax += CounterValues.SoulPerVessel;
                }
                break;
            case CounterOperation.Grub:
                after.GrubsCollected++;
                break;
            case CounterOperation.GrubReward:
                accepted = after.GrubRewards < after.GrubsCollected;
                if (accepted) after.GrubRewards++;
                break;
            case CounterOperation.Gain:
                if (change.Amount < 0) throw new ArgumentOutOfRangeException(nameof(change), "A gain adds.");
                after[change.Field] += change.Amount;
                break;
            case CounterOperation.Spend:
                if (change.Amount < 0) throw new ArgumentOutOfRangeException(nameof(change), "A spend takes.");
                accepted = after[change.Field] >= change.Amount;
                if (accepted) after[change.Field] -= change.Amount;
                break;
            case CounterOperation.RelicSale:
                CounterField sold = SoldOf(change.Field);
                accepted = after[change.Field] >= 1;
                if (accepted)
                {
                    after[change.Field]--;
                    after[sold]++;
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown gain.");
        }

        if (accepted)
        {
            _values = after;
            Version++;
        }

        var result = new CounterResult(accepted, before, Version);
        // Only a change made is remembered: a door refused for want of a key opens once the world has one.
        if (accepted) _applied.Add(operationId, result);
        return result;
    }

    private static CounterField SoldOf(CounterField relic) => relic switch
    {
        CounterField.Trinket1 => CounterField.SoldTrinket1,
        CounterField.Trinket2 => CounterField.SoldTrinket2,
        CounterField.Trinket3 => CounterField.SoldTrinket3,
        CounterField.Trinket4 => CounterField.SoldTrinket4,
        _ => throw new ArgumentOutOfRangeException(nameof(relic), relic, "Only relics are sold."),
    };
}
