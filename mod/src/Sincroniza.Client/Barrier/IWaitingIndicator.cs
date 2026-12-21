using System.Collections.Generic;
using Sincroniza.Core.Barrier;

namespace Sincroniza.Client.Barrier;

/// <summary>
/// What the player sees while waiting at the start of a fight.
/// </summary>
public interface IWaitingIndicator
{
    /// <summary>One mask per player, the first <paramref name="filled"/> full.</summary>
    void Show(IReadOnlyList<MaskOwner> masks, int filled);

    /// <summary>Everyone arrived: the fight starts in this many seconds.</summary>
    void Countdown(float seconds);

    /// <summary>Everyone arrived: the indicator announces the fight and disappears.</summary>
    void FightStarting();

    /// <summary>The player left the wait or the room: the indicator disappears.</summary>
    void Hide();
}
