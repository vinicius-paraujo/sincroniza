using Hkmp.Api.Client;
using Hkmp.Api.Server;
using System.IO;
using Modding;
using Sincroniza.Client.Loading;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Server;

namespace Sincroniza.Client {
    /// <summary>
    /// The Modding API entry point. Sincroniza is a mod of its own that depends on HKMP and uses HKMP's addon
    /// interface only as its network channel.
    /// </summary>
    public sealed class SincronizaMod : Mod, IGlobalSettings<VisualSettings> {
        internal static VisualSettings Visuals { get; } = new VisualSettings();
        public void OnLoadGlobal(VisualSettings settings) {
            Visuals.Selected = settings?.Selected ?? 0;
            if (!Sincroniza.Core.Visuals.VisualCatalog.Contains(Visuals.Selected)) Visuals.Selected = 0;
        }
        public VisualSettings OnSaveGlobal() => Visuals;

        public SincronizaMod() : base("Sincroniza") {
            // HKMP loads registered addons during its own initialization, so registering in the constructor
            // guarantees they are in place before any mod is initialized.
            ClientAddon.RegisterAddon(new SincronizaClientAddon());
            // A player can host from inside the game; the standalone server loads the server addon by itself.
            ServerAddon.RegisterAddon(new SincronizaServerAddon());

            // The Modding API preloads scenes right after constructing the mods, before any is initialized.
            var texts = new Localizer(EmbeddedTextLoader.Load(), GameLanguage.Current);
            LoadingScreenTakeover.Begin(texts.Get("mod.name"), () => EmbeddedSprite.Load("Sincroniza.Art.mascot.png"), LoadingLog());
        }

        private static ILog LoadingLog() {
            var folder = Path.GetDirectoryName(typeof(SincronizaMod).Assembly.Location);
            return new TaggedLog("Loading", FileLog.For(Path.Combine(folder, Protocol.ModLog.FileName)));
        }

        public override string GetVersion() => ModVersion.Current.ToString();
    }
}
