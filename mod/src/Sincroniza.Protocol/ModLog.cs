using System.IO;
using Hkmp.Logging;
using Sincroniza.Core.Logging;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Builds the log both addons use: the HKMP logger plus a session file in the logs folder next to the
    /// mod's assemblies. Client, server and HKMP write to the same file, so each message is tagged with its side.
    /// </summary>
    public static class ModLog
    {
        public const string FolderName = "logs";
        private static bool _hkmpCopied;

        public static FileLog Session
        {
            get
            {
                var folder = Path.Combine(Path.GetDirectoryName(typeof(ModLog).Assembly.Location), FolderName);
                var file = FileLog.Session(folder);
                lock (typeof(ModLog))
                {
                    if (!_hkmpCopied)
                    {
                        _hkmpCopied = true;
                        LogSinks.Add(new HkmpSink(file));
                    }
                }
                return file;
            }
        }

        public static ILog Create(ILogger hkmpLogger, string side) =>
            new TaggedLog(side, new CompositeLog(new HkmpLog(hkmpLogger), Session));
    }
}
