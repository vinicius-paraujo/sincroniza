using Sincroniza.Installer.Core.Domain;

namespace Sincroniza.Installer.App.ViewModels
{
    /// <summary>
    /// Warnings are reserved for states where something the user has will be replaced, so they stand out from routine installs.
    /// </summary>
    public static class StatusTone
    {
        public const string Ok = "ok";
        public const string Warn = "warn";
        public const string Block = "block";
        public const string Muted = "muted";

        public static string Of(Diagnosis diagnosis)
        {
            if (diagnosis.IsBlocked)
            {
                return Block;
            }

            switch (diagnosis.State)
            {
                case InstallState.E0NotFound:
                    return Muted;
                case InstallState.E4ApiOtherVersion:
                case InstallState.E5ApiRestoredBySteam:
                case InstallState.E9UnknownHkmp:
                    return Warn;
                default:
                    return Ok;
            }
        }
    }
}
