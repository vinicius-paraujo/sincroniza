using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>The single place where the visuals' parts are created and tied to HKMP's events.</summary>
public static class VisualComposition
{
    /// <returns>The driver, or null when another skin mod owns the knight's look.</returns>
    public static VisualDriver Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, VisualSettings settings, Localizer texts, ILog log)
    {
        // Another skin mod owns the knight's texture here, so nothing of this system may touch it. The server
        // still broadcasts other players' choices, which this client ignores.
        if (!settings.SkinsEnabled)
        {
            receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, _ => { });
            return null;
        }

        var host = new GameObject("Sincroniza Visuals");
        Object.DontDestroyOnLoad(host);
        VisualDriver driver = host.AddComponent<VisualDriver>();
        var trace = new VisualTrace(log);
        var sheets = new VisualSheets(log);
        var boundary = new FrameBoundary(trace);
        var choices = new ChoiceOwner(sender, trace);
        var looks = new LookOwner(sheets, choices, settings, api.ClientManager, texts, trace);
        MenuOwner menu = null;
        menu = new MenuOwner(sheets, settings, texts, trace, driver.Choose, work => boundary.Run(menu, work));
        sheets.Worn = looks.Worn;
        driver.Initialize(api.ClientManager, api.NetClient, sender, sheets, settings, boundary, choices, looks, menu);
        VisualBody.Register();

        // HKMP hands each instance of a collection to the handler on its own.
        receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, driver.Received);
        api.ClientManager.ConnectEvent += () =>
        {
            choices.Disconnected();
            looks.Connected();
            driver.SendChoice();
        };
        api.ClientManager.DisconnectEvent += choices.Disconnected;
        return driver;
    }
}
