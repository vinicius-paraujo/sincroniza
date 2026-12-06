using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Installation.Steps;

public sealed class InstallModStep : IInstallStep
{
    private const string OldSkinPackFolder = "Skins";

    private readonly ModPackage _package;

    public InstallModStep(ModPackage package) => _package = package;

    public ActionKind Kind => ActionKind.InstallMod;

    public Task RunAsync(InstallContext context)
    {
        Directory.CreateDirectory(context.Game.Sincroniza);
        foreach (string name in ModPackage.Files)
        {
            string destination = Path.Combine(context.Game.Sincroniza, name);
            context.Transaction.Track(destination);
            using (Stream source = _package.Open(name))
            using (FileStream target = File.Create(destination))
                source.CopyTo(target);

            if (Hashing.Sha256(destination) != _package.Sha256(name))
                throw new InvalidDataException(Localizer.Get("error.mod.verify", name));

            context.Log.Write(destination, new Message("log.mod.installed", _package.Version));
        }

        // Earlier versions read skins from a pack the player installed here; the mod now downloads them into its
        // own cache, so the pack is dead weight. Only that folder goes: the cache keeps the downloaded skins.
        string pack = Path.Combine(context.Game.Sincroniza, OldSkinPackFolder);
        if (Directory.Exists(pack))
        {
            Directory.Delete(pack, true);
            context.Log.Write(pack, new Message("log.mod.oldSkins"));
        }

        return Task.CompletedTask;
    }
}
