using Sincroniza.Core.Versioning;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// The name and version both addons report to HKMP. They must be identical on client and server.
    /// </summary>
    public static class AddonIdentity
    {
        public const string Name = "Sincroniza";

        public static string Version => ModVersion.NetworkVersion;
    }
}
