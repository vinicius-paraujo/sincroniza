using System;
using Hkmp.Logging;
using Sincroniza.Core.Logging;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Routes Sincroniza diagnostics to the HKMP addon logger. It lives here because both addons need it
    /// and this is the only shared project that may reference HKMP.
    /// </summary>
    public sealed class HkmpLog : ILog
    {
        private const string Prefix = "[Sincroniza] ";
        private readonly ILogger _logger;

        // HKMP hands addon messages to every sink, including the one that copies HKMP into the session file;
        // the message is already there, written directly by Sincroniza.
        [ThreadStatic] private static bool _forwarding;

        public HkmpLog(ILogger logger)
        {
            _logger = logger;
        }

        internal static bool Forwarding => _forwarding;

        public void Debug(string message) => Forward(_logger.Debug, message);
        public void Info(string message) => Forward(_logger.Info, message);
        public void Warn(string message) => Forward(_logger.Warn, message);
        public void Error(string message) => Forward(_logger.Error, message);

        private static void Forward(Action<string> write, string message)
        {
            _forwarding = true;
            try
            {
                write(Prefix + message);
            }
            finally
            {
                _forwarding = false;
            }
        }
    }

    /// <summary>
    /// Copies HKMP's own messages into the session file, next to Sincroniza's, so room and entity events
    /// appear with this copy's context. Debug detail stays out, like in the Modding API log by default.
    /// </summary>
    internal sealed class HkmpSink : ILogger
    {
        private const string Prefix = "[HKMP] ";
        private readonly ILog _file;

        public HkmpSink(ILog file)
        {
            _file = file;
        }

        public void Info(string message)
        {
            if (!HkmpLog.Forwarding) _file.Info(Prefix + message);
        }

        public void Fine(string message) { }
        public void Debug(string message) { }

        public void Warn(string message)
        {
            if (!HkmpLog.Forwarding) _file.Warn(Prefix + message);
        }

        public void Error(string message)
        {
            if (!HkmpLog.Forwarding) _file.Error(Prefix + message);
        }
    }
}
