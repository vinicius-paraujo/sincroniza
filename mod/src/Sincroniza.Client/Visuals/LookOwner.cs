using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Owns the appearance of every knight body in the room: the local one and those of the other players. Each frame it
/// compares what a body should show with what its renderer shows, and puts the skin back in the same frame.
/// </summary>
internal sealed class LookOwner : IVisualOwner
{
    private const ushort LocalBody = ushort.MaxValue;

    private readonly Dictionary<ushort, BodyLook> _looks = new Dictionary<ushort, BodyLook>();
    private readonly FailureCounter _reapplied = new FailureCounter();
    private readonly VisualSheets _sheets;
    private readonly SkinLibrary _library;
    private readonly ChoiceOwner _choices;
    private readonly ModSettings _settings;
    private readonly IClientManager _manager;
    private readonly VisualTrace _trace;

    public LookOwner(SkinLibrary library, ChoiceOwner choices, ModSettings settings, IClientManager manager, VisualTrace trace)
    {
        _library = library;
        _sheets = library.Sheets;
        _choices = choices;
        _settings = settings;
        _manager = manager;
        _trace = trace;
    }

    public string Name => "appearance";

    public string StateName => string.Join(", ", _looks.Select(pair => $"{Label(pair.Key)}:{pair.Value.State}"));

    /// <summary>The skins worn by the local player and by every remote player whose choice is known.</summary>
    public ICollection<SkinChoice> Worn() => new HashSet<SkinChoice>(_choices.Worn) { _settings.Choice };

    public void Tick()
    {
        var present = new HashSet<ushort>();
        GameObject local = LiveObject.Exists(HeroController.instance) ? HeroController.instance.gameObject : null;
        if (LiveObject.Exists(local)) Update(LocalBody, local, present);
        foreach (IClientPlayer player in _manager.Players)
        {
            if (player.IsInLocalScene && LiveObject.Exists(player.PlayerObject)) Update(player.Id, player.PlayerObject, present);
        }
        foreach (ushort gone in _looks.Keys.Where(body => !present.Contains(body)).ToList())
        {
            _looks[gone].Handle(LookEvent.Left);
            _looks.Remove(gone);
        }
    }

    public void Reset() => _looks.Clear();

    private void Update(ushort id, GameObject body, HashSet<ushort> present)
    {
        present.Add(id);
        if (!_looks.TryGetValue(id, out BodyLook look)) _looks[id] = look = new BodyLook();
        var visual = VisualBody.Of(body);
        bool known = Choice(id, out SkinChoice skin);
        LookEvent observed = Observe(visual, known, skin);
        Act(id, visual, look, look.Handle(observed), observed.Skin);
    }

    private bool Choice(ushort id, out SkinChoice skin)
    {
        if (id != LocalBody) return _choices.TryGetVisual(id, out skin);
        skin = _settings.Choice;
        return true;
    }

    private LookEvent Observe(VisualBody body, bool known, SkinChoice skin)
    {
        if (!known) return LookEvent.Native(NativeReason.ChoiceUnknown);
        if (skin.IsDefault) return LookEvent.Native(NativeReason.ChoseDefault);
        if (!_sheets.Has(skin)) return LookEvent.Native(_library.IsDownloading(skin) ? NativeReason.Downloading : NativeReason.SkinNotInstalled);
        if (_sheets.IsBroken(skin)) return LookEvent.Native(NativeReason.InvalidSheet);
        if (body.KeepsGameSheet(_sheets, skin)) return LookEvent.OtherCollection;
        return body.Shows(_sheets, skin) ? LookEvent.Shown(skin) : LookEvent.Missing(skin);
    }

    /// <param name="wanted">The skin of the observed event: always the current choice, never the one shown before.</param>
    private void Act(ushort id, VisualBody body, BodyLook look, LookAction action, SkinChoice wanted)
    {
        switch (action)
        {
            case LookAction.Deliver:
                body.Show(_sheets, wanted);
                break;
            case LookAction.Reapply:
                body.Show(_sheets, wanted);
                int total = _reapplied.Record(Label(id), wanted.ToString());
                if (total >= 0) _trace.Reapplied(Label(id), Scene(), wanted, total);
                break;
            case LookAction.ShowNative:
                body.Show(_sheets, SkinChoice.Default);
                _trace.Look(Label(id), Scene(), look);
                break;
            case LookAction.LogApplied:
                _trace.Look(Label(id), Scene(), look);
                break;
        }
    }

    private static string Label(ushort id) => id == LocalBody ? "local" : id.ToString();

    private static string Scene() => UnitySceneManager.GetActiveScene().name;
}
