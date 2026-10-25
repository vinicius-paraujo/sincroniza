using System.Collections.Generic;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Inspection
{
    /// <summary>
    /// Pure rules from facts to state. The checks run in the state's numeric order, so a blocking
    /// problem is always reported before anything that would be installed.
    /// </summary>
    public sealed class StateResolver
    {
        private static readonly IReadOnlyList<Message> None = new Message[0];

        private readonly ApiRelease _release;

        public StateResolver(ApiRelease release)
        {
            _release = release;
        }

        public (InstallState State, Message Situation, IReadOnlyList<Message> BlockSteps) Resolve(InstallationFacts f)
        {
            if (!f.HasExecutable)
            {
                return (InstallState.E0NotFound, M(f.GameFolder.Length == 0 ? "state.e0.empty" : "state.e0.missing"), None);
            }

            if (f.IsProtectedFolder)
            {
                return (InstallState.E1Unsupported, M("state.e1.situation"), Steps("state.e1.step1", "state.e1.step2"));
            }

            if (f.BlockingProcess != null)
            {
                var reason = f.BlockingProcess == "Hollow Knight" ? "state.e10.game" : "state.e10.manager";
                return (InstallState.E10ProcessOpen, M("state.e10.situation", f.BlockingProcess),
                    new[] { M(reason), M("state.e10.close", f.BlockingProcess) });
            }

            if (!f.CanWrite)
            {
                return (InstallState.E11NoPermission, M("state.e11.situation"), Steps("state.e11.step1", "state.e11.step2"));
            }

            if (f.GameVersion != _release.GameVersion)
            {
                return (InstallState.E2WrongGameVersion, M("state.e2.situation", _release.GameVersion), VersionSteps(f));
            }

            return (ResolveInstallable(f), SituationOf(f), None);
        }

        private static InstallState ResolveInstallable(InstallationFacts f)
        {
            switch (f.Api)
            {
                case ApiStatus.Missing: return InstallState.E3Vanilla;
                case ApiStatus.OtherVersion:
                case ApiStatus.Altered: return InstallState.E4ApiOtherVersion;
                case ApiStatus.RestoredBySteam: return InstallState.E5ApiRestoredBySteam;
            }

            switch (f.Hkmp)
            {
                case HkmpStatus.Missing: return InstallState.E6NoHkmp;
                case HkmpStatus.UpToDate: return InstallState.E8UpToDate;
                case HkmpStatus.Old: return InstallState.E7OldHkmp;
                default: return InstallState.E9UnknownHkmp;
            }
        }

        private Message SituationOf(InstallationFacts f)
        {
            switch (ResolveInstallable(f))
            {
                case InstallState.E3Vanilla: return M("state.e3.situation", f.GameVersion);
                case InstallState.E4ApiOtherVersion:
                    return f.Api == ApiStatus.Altered
                        ? M("state.e4.altered", f.ApiVersion)
                        : M("state.e4.situation", Unknown(f.ApiVersion?.ToString()), _release.Version);
                case InstallState.E5ApiRestoredBySteam: return M("state.e5.situation");
                case InstallState.E6NoHkmp: return M("state.e6.situation", f.ApiVersion);
                case InstallState.E8UpToDate:
                    if (f.Mod == ModStatus.Missing) return M("state.mod.missing", f.ApiVersion, f.HkmpVersion);
                    if (f.Mod == ModStatus.OtherBuild) return M("state.mod.other");
                    return M("state.e8.situation", f.ApiVersion, f.HkmpVersion, f.ModVersion);
                case InstallState.E7OldHkmp: return M("state.e7.situation", f.ApiVersion, f.HkmpVersion);
                default: return M("state.e9.situation", f.ApiVersion, Unknown(f.HkmpVersion));
            }
        }

        private IReadOnlyList<Message> VersionSteps(InstallationFacts f)
        {
            // Only Steam lets the installer name the exact menu; other stores get a generic instruction.
            if (f.SteamBranch == null)
            {
                return new[] { InstalledVersion(f), M("state.e2.step.other", _release.GameVersion) };
            }

            return new[]
            {
                InstalledVersion(f),
                M("state.e2.step.properties"),
                M("state.e2.step.betas", _release.GameVersion)
            };
        }

        private static Message InstalledVersion(InstallationFacts f)
        {
            if (f.SteamBranch == null)
            {
                return M("state.e2.installed", Unknown(f.GameVersion));
            }

            return f.SteamBranch.Length == 0
                ? M("state.e2.installed.default", Unknown(f.GameVersion))
                : M("state.e2.installed.branch", Unknown(f.GameVersion), f.SteamBranch);
        }

        private static object Unknown(string value) => value ?? (object)M("common.unknown");

        private static Message M(string key, params object[] args) => new Message(key, args);

        private static IReadOnlyList<Message> Steps(params string[] keys)
        {
            var steps = new Message[keys.Length];
            for (var i = 0; i < keys.Length; i++)
            {
                steps[i] = M(keys[i]);
            }

            return steps;
        }
    }
}
