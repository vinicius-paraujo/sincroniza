using System.IO;
using Hkmp.Logging;
using Sincroniza.Core.Logging;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Builds the log both addons use: the HKMP logger plus Sincroniza.log next to the mod's assemblies.
    /// Client and server write to the same file, so each message is tagged with its side.
    /// </summary>
    public static class ModLog {
        public const string FileName = "Sincroniza.log";

        public static ILog Create(ILogger hkmpLogger, string side) {
            var folder = Path.GetDirectoryName(typeof(ModLog).Assembly.Location);
            var file = FileLog.For(Path.Combine(folder, FileName));
            return new TaggedLog(side, new CompositeLog(new HkmpLog(hkmpLogger), file));
        }
    }
}
