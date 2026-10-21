using Hkmp.Logging;
using Sincroniza.Core.Logging;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Routes Sincroniza diagnostics to the HKMP addon logger. It lives here because both addons need it
    /// and this is the only shared project that may reference HKMP.
    /// </summary>
    public sealed class HkmpLog : ILog {
        private const string Prefix = "[Sincroniza] ";
        private readonly ILogger _logger;

        public HkmpLog(ILogger logger) {
            _logger = logger;
        }

        public void Debug(string message) => _logger.Debug(Prefix + message);
        public void Info(string message) => _logger.Info(Prefix + message);
        public void Warn(string message) => _logger.Warn(Prefix + message);
        public void Error(string message) => _logger.Error(Prefix + message);
    }
}
