namespace Sincroniza.Installer.Core.Domain
{
    /// <summary>
    /// What the inspectors read from disk. Kept separate from the decision logic so the
    /// state rules and the action plan can be tested without touching the file system.
    /// </summary>
    public sealed class InstallationFacts
    {
        public string GameFolder { get; set; } = string.Empty;
        public bool HasExecutable { get; set; }
        public bool IsProtectedFolder { get; set; }
        public string BlockingProcess { get; set; }
        public bool CanWrite { get; set; } = true;
        public string GameVersion { get; set; }
        public string SteamBranch { get; set; }
        public ApiStatus Api { get; set; }
        public int? ApiVersion { get; set; }
        public HkmpStatus Hkmp { get; set; }
        public string HkmpVersion { get; set; }
        public ModStatus Mod { get; set; }
        public string ModVersion { get; set; }
        public bool FullSyncEnabled { get; set; }
    }
}
