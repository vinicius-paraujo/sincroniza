using Sincroniza.Core.Logging;

namespace Sincroniza.Client.Collection;

/// <summary>
/// Keeps the count of charms owned equal to the charms marked as owned. The game adds one to the count at each
/// charm it gives, so two copies given charms at once would lose one; the marks themselves are shared and never
/// lost. The count is therefore not shared at all, and each copy derives it from the marks, as the game itself does
/// when it checks the charm achievements.
/// </summary>
internal sealed class CharmCount
{
    private const int Charms = 40;
    private static readonly System.Reflection.FieldInfo[] Owned = new System.Reflection.FieldInfo[Charms];

    static CharmCount()
    {
        for (int charm = 1; charm <= Charms; charm++) Owned[charm - 1] = typeof(PlayerData).GetField("gotCharm_" + charm);
    }

    public void Refresh(ILog log)
    {
        PlayerData data = PlayerData.instance;
        if (data == null) return;
        int count = 0;
        foreach (System.Reflection.FieldInfo field in Owned)
        {
            if (field != null && (bool)field.GetValue(data)) count++;
        }
        if (data.charmsOwned == count) return;
        log.Info($"Charms owned set to {count} from the charms marked as owned (was {data.charmsOwned}).");
        data.charmsOwned = count;
    }
}
