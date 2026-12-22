using Sincroniza.Core.Visuals;

namespace Sincroniza.Client;

/// <summary>The choices kept in the mod's global settings file, shared by every save of this copy.</summary>
public sealed class ModSettings
{
    /// <summary>The skin number of the Skin Pack era, read once from an older settings file and then cleared.</summary>
    public byte Selected { get; set; }

    public ushort SelectedSkin { get; set; }
    public byte SelectedVariant { get; set; }
    public bool SkinsEnabled { get; set; } = true;
    /// <summary>Whether the player has read who owns the community skins and how an author can have one removed.</summary>
    public bool CommunityNoticeSeen { get; set; }
    /// <summary>Whether the player has answered the welcome shown the first time the game opens with the mod.</summary>
    public bool WelcomeSeen { get; set; }
    /// <summary>Whether skins other players wear are downloaded without asking; off unless the player turns it on.</summary>
    public bool AutoDownloadOthers { get; set; }
    public ushort HudSkin { get; set; }
    public byte HudVariant { get; set; }

    /// <summary>The skin this copy wears, or the game's knight when the stored pair cannot exist.</summary>
    [Newtonsoft.Json.JsonIgnore]
    public SkinChoice Choice
    {
        get
        {
            var choice = new SkinChoice(SelectedSkin, SelectedVariant);
            return choice.IsValid ? choice : SkinChoice.Default;
        }
        set
        {
            SelectedSkin = value.Skin;
            SelectedVariant = value.Variant;
        }
    }

    /// <summary>The HUD this copy shows, or the game's own when the stored pair cannot exist.</summary>
    [Newtonsoft.Json.JsonIgnore]
    public SkinChoice Hud
    {
        get
        {
            var choice = new SkinChoice(HudSkin, HudVariant);
            return choice.IsValid ? choice : SkinChoice.Default;
        }
        set
        {
            HudSkin = value.Skin;
            HudVariant = value.Variant;
        }
    }

    /// <summary>
    /// Takes over what the settings file held, or the defaults when there was none. This instance is kept, since the
    /// rest of the mod already refers to it.
    /// </summary>
    public void Load(ModSettings saved)
    {
        saved = saved ?? new ModSettings();
        Selected = saved.Selected;
        SelectedSkin = saved.SelectedSkin;
        SelectedVariant = saved.SelectedVariant;
        SkinsEnabled = saved.SkinsEnabled;
        CommunityNoticeSeen = saved.CommunityNoticeSeen;
        WelcomeSeen = saved.WelcomeSeen;
        AutoDownloadOthers = saved.AutoDownloadOthers;
        HudSkin = saved.HudSkin;
        HudVariant = saved.HudVariant;
        MigrateLegacyChoice();
    }

    /// <summary>Carries the choice of an older settings file over, once, unless a newer choice is already stored.</summary>
    public void MigrateLegacyChoice()
    {
        if (Selected == 0) return;
        if (SelectedSkin == 0) Choice = LegacySkinNumber.ToChoice(Selected);
        Selected = 0;
    }
}
