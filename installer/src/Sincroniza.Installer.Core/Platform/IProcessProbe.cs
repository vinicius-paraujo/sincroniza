using System.Diagnostics;
using System.Linq;

namespace Sincroniza.Installer.Core.Platform
{
    public interface IProcessProbe
    {
        bool IsRunning(string processName);
    }

    public sealed class ProcessProbe : IProcessProbe
    {
        public bool IsRunning(string processName) => Process.GetProcessesByName(processName).Any();
    }
}
