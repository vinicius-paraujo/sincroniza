using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses;

/// <summary>Who may fight in each room, since rooms can have fights at the same time.</summary>
public sealed class FightRosters
{
    private readonly Dictionary<string, FightRoster> _byScene = new Dictionary<string, FightRoster>();

    /// <summary>The roster of the fight under way in a room; null when the room has none.</summary>
    public FightRoster In(string scene) =>
        scene != null && _byScene.TryGetValue(scene, out FightRoster roster) && roster.Active ? roster : null;

    public bool IsActive(uint instance) => _byScene.Values.Any(roster => roster.Active && roster.Instance == instance);

    /// <summary>The roster of the room's last fight, to be updated with what the server announced.</summary>
    public FightRoster Of(string scene)
    {
        if (!_byScene.TryGetValue(scene, out FightRoster roster)) _byScene[scene] = roster = new FightRoster();
        return roster;
    }

    public bool LocalCanFight(string scene) => In(scene)?.LocalCanFight(scene) ?? true;

    public bool CanFight(ushort id, string scene) => In(scene)?.CanFight(id, scene) ?? true;

    public void LeaveLocally(string scene) => In(scene)?.LeaveLocally(scene);

    public void Clear() => _byScene.Clear();
}
