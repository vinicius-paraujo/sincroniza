namespace Sincroniza.Client;

/// <summary>The choices kept in the mod's global settings file, shared by every save of this copy.</summary>
public sealed class ModSettings
{
    public byte Selected { get; set; }
    public bool SkinsEnabled { get; set; } = true;
    /// <summary>Whether the player has read who owns the community skins and how an author can have one removed.</summary>
    public bool CommunityNoticeSeen { get; set; }
    /// <summary>Whether the player has answered the welcome shown the first time the game opens with the mod.</summary>
    public bool WelcomeSeen { get; set; }
}
