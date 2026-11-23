namespace Sincroniza.Client.Visuals;

public sealed class VisualSettings
{
    public byte Selected { get; set; }
    public bool SkinsEnabled { get; set; } = true;
    /// <summary>Whether the player has read who owns the community skins and how an author can have one removed.</summary>
    public bool CommunityNoticeSeen { get; set; }
}
