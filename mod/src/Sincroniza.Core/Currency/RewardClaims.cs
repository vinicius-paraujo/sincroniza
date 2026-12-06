using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Currency;

/// <summary>
/// Decides which game is paid when the same object of the world pays a reward in more than one game.
/// Every game keeps its own copy of a rock or a chest and acts on it before hearing from the others, so two players
/// striking the same rock at once both see the same count of hits left, and both open a chest that neither saw open.
/// A reward paid once, such as a chest's, goes to the first game that claims it. A reward paid at every hit is paid
/// once per count, from the highest count any game reported down to one: each claim takes the highest count still
/// unpaid, whatever count its game reported, and is refused once every count is paid. A game's copy also counts the
/// swings it shows of other players, so the count a game reports can skip a hit it struck; the server still pays it.
/// </summary>
public sealed class RewardClaims
{
    private readonly Dictionary<(string Scene, string Source, string State), HashSet<int>> _paid =
        new Dictionary<(string, string, string), HashSet<int>>();
    private readonly Dictionary<(string Scene, string Source, string State), int> _start =
        new Dictionary<(string, string, string), int>();
    private readonly Dictionary<(ushort Player, uint Claim), RewardDecision> _decided =
        new Dictionary<(ushort, uint), RewardDecision>();

    public RewardDecision Decide(ushort player, uint claim, string scene, string source, string state, int number)
    {
        if (_decided.TryGetValue((player, claim), out RewardDecision known)) return known.Repeated();
        if (!_paid.TryGetValue((scene, source, state), out HashSet<int> paid))
        {
            paid = new HashSet<int>();
            _paid.Add((scene, source, state), paid);
        }
        RewardDecision decision = number <= 0 ? Once(paid) : Counted(paid, Start((scene, source, state), number));
        _decided.Add((player, claim), decision);
        return decision;
    }

    public void Disconnect(ushort player)
    {
        foreach ((ushort, uint) key in _decided.Keys.Where(key => key.Item1 == player).ToArray()) _decided.Remove(key);
    }

    private static RewardDecision Once(HashSet<int> paid) =>
        paid.Add(0) ? RewardDecision.Paid(0, -1) : RewardDecision.Refused;

    private int Start((string, string, string) key, int number)
    {
        int start = _start.TryGetValue(key, out int known) && known > number ? known : number;
        _start[key] = start;
        return start;
    }

    private static RewardDecision Counted(HashSet<int> paid, int number)
    {
        for (int count = number; count >= 1; count--)
        {
            if (!paid.Add(count)) continue;
            return RewardDecision.Paid(count, paid.Min() - 1);
        }
        return RewardDecision.Refused;
    }
}

public sealed class RewardDecision
{
    public static readonly RewardDecision Refused = new RewardDecision(false, 0, -1, false);

    private RewardDecision(bool granted, int number, int left, bool first)
    {
        Granted = granted; Number = number; Left = left; First = first;
    }

    public static RewardDecision Paid(int number, int left) => new RewardDecision(true, number, left, true);

    public bool Granted { get; }
    /// <summary>The count the server paid this claim at.</summary>
    public int Number { get; }
    /// <summary>Hits left on the object after every paid count, or -1 for a reward paid once.</summary>
    public int Left { get; }
    /// <summary>False when the same claim arrives again, for another coin of the same reward.</summary>
    public bool First { get; }

    internal RewardDecision Repeated() => Granted ? new RewardDecision(true, Number, Left, false) : this;
}
