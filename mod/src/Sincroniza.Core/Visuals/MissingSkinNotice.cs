namespace Sincroniza.Core.Visuals;

/// <summary>
/// Decides when to tell the player that someone else wears a skin this game cannot draw. One notice per
/// session is enough to explain why that player looks like the default knight.
/// </summary>
public sealed class MissingSkinNotice
{
    private bool _shown;

    public bool ShouldShow(byte visual, bool installed)
    {
        if (_shown || installed || visual == VisualCatalog.Default) return false;
        _shown = true;
        return true;
    }

    public void Reset() => _shown = false;
}
