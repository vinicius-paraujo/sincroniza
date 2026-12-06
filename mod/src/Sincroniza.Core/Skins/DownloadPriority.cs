namespace Sincroniza.Core.Skins;

/// <summary>Which download goes first; lower values are served before higher ones.</summary>
public enum DownloadPriority
{
    /// <summary>The preview of the menu entry the player is looking at.</summary>
    FocusedPreview = 0,

    /// <summary>The images of the skin the player chose for themselves.</summary>
    OwnSkin = 1,

    /// <summary>Previews of the entries next to the focused one, fetched ahead of the player.</summary>
    NeighbourPreview = 2,

    /// <summary>The images of skins other players wear.</summary>
    OtherPlayers = 3,
}
