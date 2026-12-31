using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GlobalEnums;
using Hkmp.Api.Client;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Skins;

/// <summary>
/// Owns the skins other players wear that this copy lacks. With automatic downloads they are fetched; otherwise a
/// notice asks the player to pause, and the pause menu leads to one question for every waiting skin.
/// </summary>
internal sealed class RequestOwner : IVisualOwner
{
    /// <summary>How many players the question lists by name; the rest are counted.</summary>
    private const int ListedPlayers = 4;

    private readonly SkinRequests _requests = new SkinRequests();
    private readonly RetryInterval _retries = new RetryInterval();
    private readonly SkinLibrary _library;
    private readonly ChoiceOwner _choices;
    private readonly ModSettings _settings;
    private readonly IClientManager _manager;
    private readonly Localizer _texts;
    private readonly VisualTrace _trace;
    private SkinRequestScreen _screen;
    private VisualToast _toast;
    private bool _asking;

    public RequestOwner(SkinLibrary library, ChoiceOwner choices, ModSettings settings, IClientManager manager, Localizer texts, VisualTrace trace)
    {
        _library = library;
        _choices = choices;
        _settings = settings;
        _manager = manager;
        _texts = texts;
        _trace = trace;
    }

    public string Name => "requests";

    public string StateName => $"{_requests.Pending.Count} waiting{(_asking ? ", asking" : string.Empty)}";

    public void Tick()
    {
        IReadOnlyList<SkinChoice> fetch = _requests.Observe(_choices.Known,
            skin => _library.Sheets.Has(skin) || _library.IsDownloading(skin),
            _library.State.Catalog.Lists, _settings.AutoDownloadOthers);
        foreach (SkinChoice skin in fetch.Where(skin => _retries.TryAsk(skin, Time.realtimeSinceStartup))) _library.Want(skin, DownloadPriority.OtherPlayers);
        if (_asking) return;
        if (_requests.ShouldAnnounce && PlayableMoment.Now()) Announce();
        else if (_requests.Pending.Count > 0 && PauseSettled()) Ask();
    }

    /// <summary>A new session starts with no requests and nothing refused.</summary>
    public void Connected()
    {
        _requests.Reset();
        _retries.Reset();
    }

    public void Reset()
    {
        _asking = false;
        _screen = null;
    }

    private void Announce()
    {
        _requests.Announced();
        int players = _requests.Pending.Count;
        if (!LiveObject.Exists(_toast)) _toast = VisualToast.Create();
        _toast.Show(_texts.Get("visuals.requests.title"), players == 1
            ? _texts.Get("visuals.requests.one", PlayerName(_requests.Pending[0].Key))
            : _texts.Get("visuals.requests.many", players));
    }

    private void Ask()
    {
        UIManager ui = UIManager.instance;
        if (_screen == null || !LiveObject.Exists(_screen.Screen)) _screen = new SkinRequestScreen();
        _asking = true;
        _requests.Announced();
        ui.UIGoToDynamicMenu(_screen.Screen);
        _screen.Ask(_texts.Get("visuals.requests.title"), Body(), _texts.Get("visuals.requests.download"),
            _texts.Get("visuals.requests.decline"), Answered);
    }

    private void Answered(bool download)
    {
        _asking = false;
        if (download)
        {
            foreach (SkinChoice skin in _requests.Accept()) _library.Want(skin, DownloadPriority.OtherPlayers);
        }
        else _requests.Decline();
        _trace.RequestsAnswered(download);
        UIManager ui = UIManager.instance;
        if (LiveObject.Exists(ui) && ui.menuState == MainMenuState.DYNAMIC_MENU) ui.UILeaveDynamicMenu(ui.pauseMenuScreen, MainMenuState.PAUSE_MENU);
    }

    /// <summary>One line per player with the skin, its author and its size, then the total.</summary>
    private string Body()
    {
        IReadOnlyList<KeyValuePair<ushort, SkinChoice>> pending = _requests.Pending;
        var lines = pending.Take(ListedPlayers).Select(pair => _texts.Get("visuals.requests.line",
            PlayerName(pair.Key), SkinName(pair.Value), _library.State.Catalog.Skin(pair.Value.Skin)?.Author.Name, Size(_library.MissingBytes(pair.Value)))).ToList();
        if (pending.Count > ListedPlayers) lines.Add(_texts.Get("visuals.requests.more", pending.Count - ListedPlayers));
        long total = pending.Select(pair => pair.Value).Distinct().Sum(skin => _library.MissingBytes(skin));
        lines.Add(string.Empty);
        lines.Add(_texts.Get("visuals.requests.total", Size(total)));
        return string.Join("\n", lines.ToArray());
    }

    private string SkinName(SkinChoice skin)
    {
        string language = GameLanguage.Current();
        CatalogSkin entry = _library.State.Catalog.Skin(skin.Skin);
        string name = CatalogText.In(entry?.Name, language) ?? skin.ToString();
        string variant = CatalogText.In(_library.State.Catalog.Find(skin)?.Name, language);
        return variant == null ? name : $"{name} ({variant})";
    }

    private string PlayerName(ushort id) => _manager.TryGetPlayer(id, out IClientPlayer player) ? player.Username : id.ToString(CultureInfo.InvariantCulture);

    private static string Size(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.CurrentCulture) + " MB";

    /// <summary>The pause menu is open and has finished appearing, so the question can take its place.</summary>
    private static bool PauseSettled()
    {
        UIManager ui = UIManager.instance;
        GameManager game = GameManager.instance;
        return LiveObject.Exists(ui) && LiveObject.Exists(game) && game.isPaused
            && ui.menuState == MainMenuState.PAUSE_MENU && game.inputHandler.acceptingInput;
    }
}
