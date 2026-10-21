using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    /// <summary>
    /// Uses Scarab's ".v" naming so both tools recognise the same originals. An existing ".v" is
    /// never overwritten: it may be the only copy of the original left after earlier mod installs.
    /// </summary>
    public sealed class SaveOriginalsStep : IInstallStep
    {
        private static readonly string[] ReplacedGameFiles = { "Assembly-CSharp.dll", "mscorlib.dll" };

        public ActionKind Kind => ActionKind.SaveOriginals;

        public Task RunAsync(InstallContext context)
        {
            foreach (var name in ReplacedGameFiles)
            {
                var original = Path.Combine(context.Game.Managed, name);
                var saved = original + ".v";
                if (File.Exists(original) && !File.Exists(saved))
                {
                    FileOps.CopyTracked(original, saved, context, Localizer.Get("log.originals.saved"));
                }
            }

            return Task.CompletedTask;
        }
    }
}
