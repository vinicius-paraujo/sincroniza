using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The component the game calls every frame. It hands each frame to the owners through the boundary, in order: the
/// remote choices, then the appearance of the bodies, then the menu after the interface has updated.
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
    private uint _sequence;

    public VisualSheets Sheets { get; private set; }
    public VisualSettings Settings { get; private set; }

    /// <summary>The applied skin, or the default when the chosen one is not installed here.</summary>
    public byte Selected => Sheets.Resolve(Settings.Selected);

    /// <summary>The open visuals screen, for the development scenarios.</summary>
    public object OpenMenuView => _menu.OpenView;

    /// <summary>The skin this copy knows for a remote player, for the development scenarios.</summary>
    public bool TryGetRemoteVisual(ushort player, out byte visual) => _choices.TryGetVisual(player, out visual);

    internal void Initialize(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
        VisualSheets sheets, VisualSettings settings, FrameBoundary boundary, ChoiceOwner choices, LookOwner looks, MenuOwner menu)
    {
        _manager = manager;
        _network = network;
        _sender = sender;
        Sheets = sheets;
        Settings = settings;
        _boundary = boundary;
        _choices = choices;
        _looks = looks;
        _menu = menu;
    }

    /// <summary>Applies a confirmed skin and announces it.</summary>
    public void Choose(byte visual)
    {
        if (Sheets.Resolve(visual) != visual) return;
        Settings.Selected = visual;
        SendChoice();
    }

    internal void SendChoice()
    {
        if (_network.IsConnected) _sender.SendSingleData(PacketId.VisualChoice, new VisualChoicePacket { Visual = Selected, Sequence = ++_sequence });
    }

    internal void Received(VisualStatePacket state) => _boundary.Run(_choices, () => _choices.Received(state));

    private void Update()
    {
        _boundary.Run(_choices, () => _choices.Tick(_manager.Players.Select(player => player.Id).ToList(), Time.unscaledDeltaTime));
        _boundary.Run(_looks, _looks.Tick);
    }

    private void LateUpdate() => _boundary.Run(_menu, _menu.Tick);
}
