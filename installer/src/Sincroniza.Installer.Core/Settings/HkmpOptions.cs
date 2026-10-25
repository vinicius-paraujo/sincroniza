namespace Sincroniza.Installer.Core.Settings
{
    /// <summary>
    /// The only HKMP options the installer may change. Keeping them in one type makes the write scope explicit.
    /// </summary>
    public sealed class HkmpOptions
    {
        public const string FullSynchronisationKey = "FullSynchronisation";
        public const string DisplayPingKey = "DisplayPing";
        public const string ServerSettingsKey = "ServerSettings";
        public const string IsPvpEnabledKey = "IsPvpEnabled";

        public static readonly string[] Keys = { FullSynchronisationKey, DisplayPingKey };

        public bool FullSynchronisation { get; set; }
        public bool DisplayPing { get; set; }
        public bool IsPvpEnabled { get; set; }

        public bool Get(string key) => key == FullSynchronisationKey ? FullSynchronisation : DisplayPing;

        public HkmpOptions Copy() => new HkmpOptions
        {
            FullSynchronisation = FullSynchronisation,
            DisplayPing = DisplayPing,
            IsPvpEnabled = IsPvpEnabled
        };

        public bool SameAs(HkmpOptions other) =>
            FullSynchronisation == other.FullSynchronisation && DisplayPing == other.DisplayPing &&
            IsPvpEnabled == other.IsPvpEnabled;
    }
}
