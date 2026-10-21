namespace Sincroniza.Core.Versioning {
    /// <summary>
    /// The single source of the mod's version, shared by the client and the server.
    /// </summary>
    public static class ModVersion {
        public static readonly SemanticVersion Current = new SemanticVersion(0, 1, 0);

        /// <summary>
        /// The version reported to HKMP. HKMP only accepts a client whose addon version string matches the
        /// server's exactly, so reporting the major number alone lets minor and patch releases play together.
        /// </summary>
        public static string NetworkVersion => Current.Major.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
