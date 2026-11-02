using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Settings;
using Sincroniza.Installer.Core.Steam;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Inspection
{
    /// <summary>
    /// Reads everything the decision rules need. It stops at the first blocking fact,
    /// because later reads would be meaningless or would touch files the user must fix first.
    /// </summary>
    public sealed class FactsCollector
    {
        private static readonly (string Process, string Label)[] BlockingProcesses =
        {
            ("hollow_knight", "Hollow Knight"),
            ("Hollow Knight", "Hollow Knight"),
            ("Scarab", "Scarab"),
            ("Lumafly", "Lumafly")
        };

        private readonly IProcessProbe _processes;
        private readonly ApiInspector _api;
        private readonly HkmpInspector _hkmp;
        private readonly ModInspector _mod;
        private readonly HkmpSettingsFile _settings;
        private readonly SteamLocator _steam;
        private readonly InstallLog _log;

        public FactsCollector(IProcessProbe processes, ApiInspector api, HkmpInspector hkmp, ModInspector mod,
            HkmpSettingsFile settings, SteamLocator steam, InstallLog log)
        {
            _processes = processes;
            _api = api;
            _hkmp = hkmp;
            _mod = mod;
            _settings = settings;
            _steam = steam;
            _log = log;
        }

        public InstallationFacts Collect(GamePaths game)
        {
            var facts = new InstallationFacts { GameFolder = game.Root, HasExecutable = game.HasExecutable };
            if (!facts.HasExecutable)
            {
                return facts;
            }

            _log.Read(game.Executable, new Message("log.game.executable"));
            facts.IsProtectedFolder = game.IsProtectedByWindows;
            facts.BlockingProcess = BlockingProcesses.FirstOrDefault(p => _processes.IsRunning(p.Process)).Label;
            facts.CanWrite = WriteAccess.CanWrite(game.GameAssembly);
            if (facts.IsProtectedFolder || facts.BlockingProcess != null || !facts.CanWrite)
            {
                return facts;
            }

            facts.GameVersion = AssemblyConstants.Read(game.GameAssembly, "Constants", "GAME_VERSION") as string;
            _log.Read(game.GameAssembly, new Message("log.game.version", (object) facts.GameVersion ?? new Message("common.unknown")));
            facts.SteamBranch = _steam.ReadBranch(game);

            (facts.Api, facts.ApiVersion) = _api.Inspect(game);
            (facts.Hkmp, facts.HkmpVersion) = _hkmp.Inspect(game);
            (facts.Mod, facts.ModVersion) = _mod.Inspect(game);
            facts.FullSyncEnabled = _settings.Read().FullSynchronisation;
            return facts;
        }
    }
}
