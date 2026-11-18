using System;
using System.IO;
using System.Reflection;

namespace Sincroniza.Core.Tests.HkmpPayloads
{
    // The HKMP build the installer ships; tests read it instead of the source, so they check what players get.
    internal static class HkmpPayload
    {
        private static readonly Lazy<Assembly> Loaded = new Lazy<Assembly>(() => Assembly.ReflectionOnlyLoadFrom(Path()));

        public static Assembly Assembly => Loaded.Value;

        private static string Path()
        {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (folder != null && !Directory.Exists(System.IO.Path.Combine(folder.FullName, "installer"))) folder = folder.Parent;
            if (folder == null) throw new InvalidOperationException("The installer folder with the HKMP payload was not found.");
            return System.IO.Path.Combine(folder.FullName, "installer", "src", "Sincroniza.Installer.Core", "Payload", "HKMP.dll");
        }
    }
}
