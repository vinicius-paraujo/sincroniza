using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Core.Localization;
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
    private readonly MissingSkinNotice _notice = new MissingSkinNotice();
    private readonly VisualSheets _sheets;
    private readonly ChoiceOwner _choices;
    private readonly VisualSettings _settings;
    private readonly IClientManager _manager;
    private readonly Localizer _texts;
    private readonly VisualTrace _trace;
    private VisualToast _toast;

    public LookOwner(VisualSheets sheets, ChoiceOwner choices, VisualSettings settings, IClientManager manager, Localizer texts, VisualTrace trace)
    {
        _sheets = sheets;
        _choices = choices;
        _settings = settings;
        _manager = manager;
        _texts = texts;
        _trace = trace;
    }

    public string Name => "appearance";

    public string StateName => string.Join(", ", _looks.Select(pair => $"{Label(pair.Key)}:{pair.Value.State}"));

    /// <summary>The skins worn by the local player and by every remote player whose choice is known.</summary>
    public ICollection<byte> Worn() => new HashSet<byte>(_choices.Worn) { _settings.Selected };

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

    /// <summary>A new session may hold players with skins this copy lacks, so the notice can show again.</summary>
    public void Connected() => _notice.Reset();

    public void Reset() => _looks.Clear();

    private void Update(ushort id, GameObject body, HashSet<ushort> present)
    {
        present.Add(id);
        if (!_looks.TryGetValue(id, out BodyLook look)) _looks[id] = look = new BodyLook();
        var visual = VisualBody.Of(body);
        bool known = Choice(id, out byte skin);
        LookEvent observed = Observe(visual, known, skin);
        Act(id, visual, look, look.Handle(observed), observed.Skin);
    }

    private bool Choice(ushort id, out byte skin)
    {
        if (id != LocalBody) return _choices.TryGetVisual(id, out skin);
        skin = _settings.Selected;
        return true;
    }

    private LookEvent Observe(VisualBody body, bool known, byte skin)
    {
        if (!known) return LookEvent.Native(NativeReason.ChoiceUnknown);
        if (skin == VisualCatalog.Default) return LookEvent.Native(NativeReason.ChoseDefault);
        if (!_sheets.Has(skin)) return LookEvent.Native(NativeReason.SkinNotInstalled);
        if (_sheets.IsBroken(skin)) return LookEvent.Native(NativeReason.InvalidSheet);
        if (body.InOtherCollection) return LookEvent.OtherCollection;
        return body.Shows(_sheets, skin) ? LookEvent.Shown(skin) : LookEvent.Missing(skin);
    }

    /// <param name="wanted">The skin of the observed event: always the current choice, never the one shown before.</param>
    private void Act(ushort id, VisualBody body, BodyLook look, LookAction action, byte wanted)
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
                body.Show(_sheets, VisualCatalog.Default);
                _trace.Look(Label(id), Scene(), look);
                if (look.Reason == NativeReason.SkinNotInstalled) Notify(id);
                break;
            case LookAction.LogApplied:
                _trace.Look(Label(id), Scene(), look);
                break;
        }
    }

    private void Notify(ushort id)
    {
        if (!Choice(id, out byte skin) || !_notice.ShouldShow(skin, false) || !_manager.TryGetPlayer(id, out IClientPlayer player)) return;
        if (!LiveObject.Exists(_toast)) _toast = VisualToast.Create();
        _toast.Show(_texts.Get("visuals.missing.title"), _texts.Get("visuals.missing.body", player.Username));
    }

    private static string Label(ushort id) => id == LocalBody ? "local" : id.ToString();

    private static string Scene() => UnitySceneManager.GetActiveScene().name;
}
