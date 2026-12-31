using System.IO;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Skins;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>The single place where the visuals' parts are created and tied to HKMP's events.</summary>
public static class VisualComposition
{
    /// <summary>The folder next to the mod where downloaded skins and the last catalog are kept.</summary>
    public const string CacheFolderName = "SkinCache";

    /// <returns>The driver, or null when another skin mod owns the knight's look.</returns>
    public static VisualDriver Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, ModSettings settings, Localizer texts, System.Func<bool> inFight, ILog log)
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
        string folder = Path.Combine(Path.GetDirectoryName(typeof(VisualComposition).Assembly.Location) ?? ".", CacheFolderName);
        var library = new SkinLibrary(new SkinCache(folder), log);
        var boundary = new FrameBoundary(trace);
        var choices = new ChoiceOwner(sender, trace);
        var looks = new LookOwner(library, choices, settings, api.ClientManager, trace);
        var requests = new RequestOwner(library, choices, settings, api.ClientManager, texts, trace);
        var unlisted = new UnlistedOwner(library, choices, settings);
        var hud = new HudOwner(library, settings, choices);
        MenuOwner menu = null;
        menu = new MenuOwner(library, hud, settings, texts, trace, driver.Choose, driver.ChooseHud, work => boundary.Run(menu, work), inFight);
        library.Sheets.Worn = looks.Worn;
        driver.Initialize(api.ClientManager, api.NetClient, sender, library, settings, texts, boundary, choices, looks, unlisted, requests, hud, menu);
        VisualBody.Register();

        // The saved catalog may already name the chosen skin; the site is asked right away for a fresh one.
        library.Want(settings.Choice, DownloadPriority.OwnSkin);
        library.CatalogChanged += driver.CatalogArrived;
        library.Refresh();

        // HKMP hands each instance of a collection to the handler on its own.
        receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, driver.Received);
        api.ClientManager.ConnectEvent += () =>
        {
            choices.Disconnected();
            requests.Connected();
            unlisted.Connected();
            driver.SendChoice();
        };
        api.ClientManager.DisconnectEvent += choices.Disconnected;
        return driver;
    }
}
