namespace Sincroniza.Core.Logging
{
    /// <summary>
    /// Diagnostic output. Messages are for developers and must never contain player data or network addresses.
    /// </summary>
    public interface ILog
    {
        void Debug(string message);
        void Info(string message);
        void Warn(string message);
        void Error(string message);
    }
}
