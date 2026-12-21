using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Barrier;

public enum MaskOwnerKind
{
    /// <summary>This copy's own player.</summary>
    Local,
    /// <summary>Another connected player.</summary>
    Remote,
    /// <summary>A player the server counts whom this copy does not know yet.</summary>
    Unknown,
}

/// <summary>Whose mask one slot of the waiting band shows.</summary>
public readonly struct MaskOwner
{
    private MaskOwner(MaskOwnerKind kind, ushort player)
    {
        Kind = kind;
        Player = player;
    }

    public MaskOwnerKind Kind { get; }

    /// <summary>The remote player's ID; meaningless for the other kinds.</summary>
    public ushort Player { get; }

    public static MaskOwner Local => new MaskOwner(MaskOwnerKind.Local, 0);
    public static MaskOwner Unknown => new MaskOwner(MaskOwnerKind.Unknown, 0);
    public static MaskOwner Remote(ushort player) => new MaskOwner(MaskOwnerKind.Remote, player);
}

/// <summary>
/// The masks of the waiting band, one per player: those waiting first, full, then those still on their way, empty.
/// Each mask is drawn from its player's HUD.
/// </summary>
public static class WaitingMasks
{
    /// <param name="arrived">The players the server reports waiting; the one this copy does not know as remote is itself.</param>
    /// <param name="remote">The other players this copy knows to be connected.</param>
    /// <param name="required">How many players the fight waits for.</param>
    /// <param name="localWaiting">Whether this copy's player waits, even before the server counted it.</param>
    /// <param name="filled">How many masks, from the first, are full.</param>
    public static IReadOnlyList<MaskOwner> Order(IEnumerable<ushort> arrived, ICollection<ushort> remote, int required, bool localWaiting, out int filled)
    {
        var owners = new List<MaskOwner>();
        var waiting = arrived.Distinct().OrderBy(player => player).ToList();
        // The local player is the one waiting whom this copy does not see as another player.
        if (localWaiting || waiting.Any(player => !remote.Contains(player))) owners.Add(MaskOwner.Local);
        owners.AddRange(waiting.Where(remote.Contains).Select(MaskOwner.Remote));
        filled = owners.Count;
        owners.AddRange(remote.Where(player => !waiting.Contains(player)).OrderBy(player => player).Select(MaskOwner.Remote).Take(required - owners.Count));
        while (owners.Count < required) owners.Add(MaskOwner.Unknown);
        return owners;
    }
}
