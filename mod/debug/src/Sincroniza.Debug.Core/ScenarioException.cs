using System;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// A scenario file that cannot be run as written.
    /// </summary>
    public sealed class ScenarioException : Exception
    {
        public ScenarioException(string message) : base(message)
        {
        }
    }
}
