using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;

namespace Sincroniza.Installer.Core.Installation
{
    /// <summary>
    /// One step per planned action, so adding an action never changes the existing steps.
    /// </summary>
    public interface IInstallStep
    {
        ActionKind Kind { get; }

        Task RunAsync(InstallContext context);
    }
}
