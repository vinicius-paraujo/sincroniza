namespace Sincroniza.Installer.Core.Domain
{
    /// <summary>
    /// The numeric prefix fixes the order in which states are checked: earlier states block later ones.
    /// </summary>
    public enum InstallState
    {
        E0NotFound,
        E1Unsupported,
        E2WrongGameVersion,
        E3Vanilla,
        E4ApiOtherVersion,
        E5ApiRestoredBySteam,
        E6NoHkmp,
        E7OldHkmp,
        E8UpToDate,
        E9UnknownHkmp,
        E10ProcessOpen,
        E11NoPermission
    }
}
