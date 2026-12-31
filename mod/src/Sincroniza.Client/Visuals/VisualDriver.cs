using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The component the game calls every frame. It hands each frame to the owners through the boundary, in order: the
/// skins site's results, the remote choices, then the appearance of the bodies, then the menu after the interface
/// has updated.
/// </summary>
public sealed class VisualDriver : MonoBehaviour
{
    private IClientManager _manager;
    private INetClient _network;
    private IClientAddonNetworkSender<PacketId> _sender;
    private FrameBoundary _boundary;
    private ChoiceOwner _choices;
    private LookOwner _looks;
    private MenuOwner _menu;
    private HudOwner _hud;
    private RequestOwner _requests;
    private UnlistedOwner _unlisted;
    private SkinLibrary _library;
    private uint _sequence;
    private Localizer _texts;
    private VisualToast _toast;

    public VisualSheets Sheets => _library.Sheets;
    public ModSettings Settings { get; private set; }

    /// <summary>The chosen skin, which the others are told about even while its files download here.</summary>
    public SkinChoice Selected => Settings.Choice;

    /// <summary>The open visuals screen, for the development scenarios.</summary>
    public object OpenMenuView => _menu.OpenView;

    /// <summary>The skin this copy knows for a remote player, for the development scenarios.</summary>
    public bool TryGetRemoteVisual(ushort player, out SkinChoice visual) => _choices.TryGetVisual(player, out visual);

    internal SkinLibrary Library => _library;

    /// <summary>The atlas each mask of the waiting band is drawn from.</summary>
    public Texture MaskAtlas(Sincroniza.Core.Barrier.MaskOwner owner) => _hud.MaskAtlas(owner);

    /// <summary>Asks for a skin's missing images, for the development scenarios; true once all are here.</summary>
    public bool EnsureDownloaded(SkinChoice visual)
    {
        if (Sheets.Has(visual)) return true;
        _library.Want(visual, DownloadPriority.OwnSkin);
        return false;
    }

    internal void Initialize(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
        SkinLibrary library, ModSettings settings, Localizer texts, FrameBoundary boundary, ChoiceOwner choices, LookOwner looks, UnlistedOwner unlisted, RequestOwner requests, HudOwner hud, MenuOwner menu)
    {
        _manager = manager;
        _network = network;
        _sender = sender;
        _library = library;
        Settings = settings;
        _texts = texts;
        _boundary = boundary;
        _choices = choices;
        _looks = looks;
        _menu = menu;
        _hud = hud;
        _requests = requests;
        _unlisted = unlisted;
    }

    /// <summary>Wears a confirmed skin and announces it; a skin not downloaded yet is fetched before anything else.</summary>
    public void Choose(SkinChoice visual)
    {
        if (!visual.IsDefault && _library.State.Catalog.Find(visual) == null) return;
        Settings.Choice = visual;
        _library.Want(visual, DownloadPriority.OwnSkin);
        SendChoice();
    }

    /// <summary>Shows a confirmed HUD. Only the waiting band shows it to the others, so they are told too.</summary>
    public void ChooseHud(SkinChoice hud)
    {
        if (!hud.IsDefault && _library.State.Huds.Find(hud) == null) return;
        Settings.Hud = hud;
        _library.Want(hud, DownloadPriority.OwnSkin);
        SendChoice();
    }

    /// <summary>
    /// The site answered: a skin it no longer lists goes back to the game's knight, with a notice; otherwise the
    /// chosen skin is fetched if any of its files is missing.
    /// </summary>
    internal void CatalogArrived(CatalogState state)
    {
        // A HUD the site withdrew goes back to the game's without a notice: only this player sees it.
        if (state.Online && !state.Huds.Lists(Settings.Hud))
        {
            Settings.Hud = SkinChoice.Default;
            SendChoice();
        }
        if (SkinMenu.Withdrawn(Selected, state))
        {
            Settings.Choice = SkinChoice.Default;
            SendChoice();
            if (!LiveObject.Exists(_toast)) _toast = VisualToast.Create();
            _toast.Show(_texts.Get("visuals.withdrawn.title"), _texts.Get("visuals.withdrawn.body"));
            return;
        }
        _library.Want(Selected, DownloadPriority.OwnSkin);
    }

    internal void SendChoice()
    {
        if (_network.IsConnected) _sender.SendEvent(PacketId.VisualChoice, new VisualChoicePacket { Visual = Selected, Hud = Settings.Hud, Sequence = ++_sequence });
    }

    internal void Received(VisualStatePacket state) => _boundary.Run(_choices, () => _choices.Received(state));

    private void Update()
    {
        _boundary.Run(_library, _library.Tick);
        _boundary.Run(_choices, () => _choices.Tick(_manager.Players.Select(player => player.Id).ToList(), Time.unscaledDeltaTime));
        _boundary.Run(_looks, _looks.Tick);
        _boundary.Run(_unlisted, _unlisted.Tick);
        _boundary.Run(_requests, _requests.Tick);
        _boundary.Run(_hud, _hud.Tick);
    }

    private void LateUpdate() => _boundary.Run(_menu, _menu.Tick);

    private void OnDestroy() => _library?.Dispose();
}
