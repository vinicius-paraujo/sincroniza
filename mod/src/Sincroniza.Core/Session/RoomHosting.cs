namespace Sincroniza.Core.Session;

/// <summary>
/// Which players may run a room for the others. The room's host runs its enemies, and a boss aims at the host's own
/// knight; a dead or watching knight has no body to aim at, so a boss run by one hides and the fight never ends.
/// </summary>
public static class RoomHosting
{
    public static bool MayHost(CombatStatus status) => status != CombatStatus.Dead && status != CombatStatus.Spectating;
}
