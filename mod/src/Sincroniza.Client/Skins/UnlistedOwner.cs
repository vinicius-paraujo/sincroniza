using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Skins;

/// <summary>
/// Reads the site's catalog again when another player wears a skin this copy's catalog lacks, or a HUD when those of
/// other players are downloaded. The owners of skins and HUDs then find the entry and request its files.
/// </summary>
internal sealed class UnlistedOwner : IVisualOwner
{
    private readonly UnlistedSkins _unlisted = new UnlistedSkins();
    private readonly SkinLibrary _library;
    private readonly ChoiceOwner _choices;
    private readonly ModSettings _settings;

    public UnlistedOwner(SkinLibrary library, ChoiceOwner choices, ModSettings settings)
    {
        _library = library;
        _choices = choices;
        _settings = settings;
        _library.CatalogChanged += state => _unlisted.Answered(state.Online);
    }

    public string Name => "unlisted";

    public string StateName => $"revision {_library.State.Catalog.Revision}";

    public void Tick()
    {
        IEnumerable<SkinChoice> worn = _settings.AutoDownloadOthers ? _choices.Worn.Concat(_choices.Huds) : _choices.Worn;
        if (_unlisted.ShouldRefresh(worn, _library.State.All.Lists, Time.realtimeSinceStartup)) _library.Refresh();
    }

    /// <summary>A new session asks the site again about entries it did not list before.</summary>
    public void Connected() => _unlisted.Reset();

    public void Reset() => _unlisted.Reset();
}
