using Hkmp.Api.Client;
using Hkmp.Api.Server;
using Modding;
using Sincroniza.Client.Loading;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Server;

namespace Sincroniza.Client;

/// <summary>
/// The Modding API entry point. Sincroniza is a mod of its own that depends on HKMP and uses HKMP's addon
/// interface only as its network channel.
/// </summary>
public sealed class SincronizaMod : Mod, IGlobalSettings<ModSettings>
{
    internal static ModSettings Settings { get; } = new ModSettings();
    public void OnLoadGlobal(ModSettings settings)
    {
        Settings.Selected = settings?.Selected ?? 0;
        Settings.SelectedSkin = settings?.SelectedSkin ?? 0;
        Settings.SelectedVariant = settings?.SelectedVariant ?? 0;
        Settings.AutoDownloadOthers = settings?.AutoDownloadOthers ?? false;
        Settings.MigrateLegacyChoice();
        Settings.SkinsEnabled = settings?.SkinsEnabled ?? true;
        Settings.CommunityNoticeSeen = settings?.CommunityNoticeSeen ?? false;
        Settings.WelcomeSeen = settings?.WelcomeSeen ?? false;
    }
    public ModSettings OnSaveGlobal() => Settings;

    public SincronizaMod() : base("Sincroniza")
    {
        // HKMP loads registered addons during its own initialization, so registering in the constructor
        // guarantees they are in place before any mod is initialized.
        ClientAddon.RegisterAddon(new SincronizaClientAddon());
        // A player can host from inside the game; the standalone server loads the server addon by itself.
        ServerAddon.RegisterAddon(new SincronizaServerAddon());

        // The Modding API preloads scenes right after constructing the mods, before any is initialized.
        var texts = new Localizer(EmbeddedTextLoader.Load(), GameLanguage.Current);
        LoadingScreenTakeover.Begin(texts.Get("mod.name"), () => EmbeddedSprite.Load("Sincroniza.Art.mascot.png"), LoadingLog());
    }

    private static ILog LoadingLog()
    {
        return new TaggedLog("Loading", Protocol.ModLog.Session);
    }

    public override string GetVersion() => ModVersion.Current.ToString();
}
