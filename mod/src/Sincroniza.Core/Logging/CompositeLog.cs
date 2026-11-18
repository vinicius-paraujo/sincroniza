namespace Sincroniza.Core.Logging
{
    /// <summary>
    /// Sends every message to several logs.
    /// </summary>
    public sealed class CompositeLog : ILog
    {
        private readonly ILog[] _logs;

        public CompositeLog(params ILog[] logs)
        {
            _logs = logs;
        }

        public void Debug(string message)
        {
            foreach (var log in _logs) log.Debug(message);
        }

        public void Info(string message)
        {
            foreach (var log in _logs) log.Info(message);
        }

        public void Warn(string message)
        {
            foreach (var log in _logs) log.Warn(message);
        }

        public void Error(string message)
        {
            foreach (var log in _logs) log.Error(message);
        }
    }
}
