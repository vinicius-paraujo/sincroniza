using System.Collections.Generic;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Settings;

namespace Sincroniza.Installer.Core.Inspection
{
    /// <summary>
    /// Pure rules from facts to the list of actions shown to the user.
    /// Only what is out of date is planned, unless the user asked to reinstall everything.
    /// </summary>
    public sealed class ActionPlanner
    {
        private readonly ApiRelease _release;
        private readonly string _modVersion;

        public ActionPlanner(ApiRelease release, string modVersion)
        {
            _release = release;
            _modVersion = modVersion;
        }

        public IReadOnlyList<PlannedAction> Plan(InstallationFacts f, bool reinstall)
        {
            var actions = new List<PlannedAction>();
            if (reinstall || f.Api != ApiStatus.Ok)
            {
                PlanApi(f, actions);
            }

            if (reinstall || f.Hkmp != HkmpStatus.UpToDate)
            {
                PlanHkmp(f, actions);
            }

            if (reinstall || f.Mod != ModStatus.UpToDate)
            {
                actions.Add(Action(ActionKind.InstallMod,
                    M(f.Mod == ModStatus.Missing ? "action.mod.install" : "action.mod.update", _modVersion ?? (object)M("common.unknown")), M("action.mod.files")));
            }

            if (reinstall || !f.FullSyncEnabled)
            {
                actions.Add(Action(ActionKind.EnableFullSync, M("action.fullsync"), M("action.fullsync.detail", HkmpSettingsFile.FileName)));
            }

            return actions;
        }

        private void PlanApi(InstallationFacts f, List<PlannedAction> actions)
        {
            actions.Add(Action(ActionKind.DownloadApi, M("action.api.download", _release.Version),
                M("action.api.download.detail", (_release.ZipSize / 1048576.0).ToString("0.0"), Hashing.Short(_release.ZipSha256))));

            // Originals only exist while the game assembly is unmodded; afterwards the previous API is what gets replaced.
            var gameIsUnmodded = f.Api == ApiStatus.Missing || f.Api == ApiStatus.RestoredBySteam;
            actions.Add(gameIsUnmodded
                ? Action(ActionKind.SaveOriginals, M("action.originals"), M("action.originals.detail"))
                : Action(ActionKind.BackupApi, M("action.api.backup"), M("action.api.backup.detail")));

            actions.Add(Action(ActionKind.InstallApi, M("action.api.install"), M("action.api.install.detail", _release.Files.Count)));
        }

        private static void PlanHkmp(InstallationFacts f, List<PlannedAction> actions)
        {
            var present = f.Hkmp != HkmpStatus.Missing;
            if (present)
            {
                actions.Add(new PlannedAction(ActionKind.BackupHkmp, M("action.hkmp.backup"),
                    M("action.hkmp.backup.detail", f.HkmpVersion ?? (object)M("common.unknown")), isOptional: true));
            }

            actions.Add(Action(ActionKind.InstallHkmp,
                f.Hkmp == HkmpStatus.Old ? M("action.hkmp.update", f.HkmpVersion, HkmpPackage.Version) : M("action.hkmp.install", HkmpPackage.Version),
                present ? M("action.hkmp.keeps") : M("action.hkmp.files")));
        }

        private static PlannedAction Action(ActionKind kind, Message label, Message detail) => new PlannedAction(kind, label, detail);

        private static Message M(string key, params object[] args) => new Message(key, args);
    }
}
