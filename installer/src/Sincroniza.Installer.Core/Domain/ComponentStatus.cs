namespace Sincroniza.Installer.Core.Domain
{
    public enum ApiStatus
    {
        Missing,
        RestoredBySteam,
        OtherVersion,
        Altered,
        Ok
    }

    public enum HkmpStatus
    {
        Missing,
        Old,
        Unknown,
        UpToDate
    }

    public enum ModStatus
    {
        Missing,
        OtherBuild,
        UpToDate
    }
}
