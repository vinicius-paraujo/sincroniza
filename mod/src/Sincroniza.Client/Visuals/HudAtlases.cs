using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The HUD atlases decoded here: this player's, shown in its HUD, and those of the other players, whose masks the
/// waiting band draws. An atlas stays decoded while someone connected has its HUD. Other players' HUDs are
/// downloaded only when the player lets other players' skins download on their own.
/// </summary>
internal sealed class HudAtlases
{
    private const int AtlasSize = 2048;

    private readonly Dictionary<SkinChoice, Texture2D> _decoded = new Dictionary<SkinChoice, Texture2D>();
    private readonly HashSet<SkinChoice> _asked = new HashSet<SkinChoice>();
    private readonly SkinLibrary _library;
    private readonly ModSettings _settings;
    private readonly ChoiceOwner _choices;

    public HudAtlases(SkinLibrary library, ModSettings settings, ChoiceOwner choices)
    {
        _library = library;
        _settings = settings;
        _choices = choices;
    }

    /// <summary>Asks for the other players' HUDs and frees the atlases nobody connected has.</summary>
    public void Tick()
    {
        var worn = new HashSet<SkinChoice>(_choices.Huds) { _settings.Hud };
        worn.Remove(SkinChoice.Default);
        if (_settings.AutoDownloadOthers)
            foreach (SkinChoice hud in worn.Where(hud => hud != _settings.Hud && !_asked.Contains(hud) && !_library.HudSheets.Has(hud)))
            {
                _asked.Add(hud);
                _library.Want(hud, DownloadPriority.OtherPlayers);
            }
        foreach (SkinChoice idle in _decoded.Keys.Where(hud => !worn.Contains(hud)).ToList())
        {
            if (_decoded[idle] != null) Object.Destroy(_decoded[idle]);
            _decoded.Remove(idle);
        }
    }

    /// <summary>A HUD's atlas, or null when it brings none, is not downloaded, or cannot be decoded.</summary>
    public Texture2D Atlas(SkinChoice hud)
    {
        if (hud.IsDefault) return null;
        if (_decoded.TryGetValue(hud, out Texture2D atlas)) return atlas;
        if (!_library.HudSheets.Has(hud)) return null;
        // A HUD without an atlas, or with a broken one, is remembered as such so it is not read again.
        return _decoded[hud] = _library.HudSheets.Decode(hud, CatalogFile.Hud, AtlasSize, AtlasSize);
    }

    public void Reset()
    {
        foreach (Texture2D atlas in _decoded.Values.Where(atlas => atlas != null)) Object.Destroy(atlas);
        _decoded.Clear();
        _asked.Clear();
    }
}
