namespace Sincroniza.Core.Logging
{
    /// <summary>
    /// Prefixes every message with a tag, such as the side that wrote it.
    /// </summary>
    public sealed class TaggedLog : ILog
    {
        private readonly string _prefix;
        private readonly ILog _inner;

        public TaggedLog(string tag, ILog inner)
        {
            _prefix = "[" + tag + "] ";
            _inner = inner;
        }

        public void Debug(string message) => _inner.Debug(_prefix + message);
        public void Info(string message) => _inner.Info(_prefix + message);
        public void Warn(string message) => _inner.Warn(_prefix + message);
        public void Error(string message) => _inner.Error(_prefix + message);
    }
}
