namespace Sincroniza.Core.Visuals;

/// <summary>
/// Reads the one-byte skin number older settings files kept. The two skins that were built into the mod kept
/// their numbers in the catalog; the Skin Pack's numbers mean nothing there, so they go back to the game's knight.
/// </summary>
public static class LegacySkinNumber
{
    public static SkinChoice ToChoice(byte number) => number == 1 || number == 2 ? new SkinChoice(number, 1) : SkinChoice.Default;
}
