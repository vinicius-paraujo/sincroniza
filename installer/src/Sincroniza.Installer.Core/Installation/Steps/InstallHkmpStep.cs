using System;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Installation.Steps;

/// <summary>
/// Only the HKMP binaries are replaced; skins and the server lists in the same folder belong to the user.
/// </summary>
public sealed class InstallHkmpStep : IInstallStep
{
    private readonly HkmpPackage _package;

    public InstallHkmpStep(HkmpPackage package)
    {
        _package = package;
    }

    public ActionKind Kind => ActionKind.InstallHkmp;

    public Task RunAsync(InstallContext context)
    {
        Directory.CreateDirectory(context.Game.Hkmp);
        foreach (string name in HkmpPackage.Files)
        {
            string destination = Path.Combine(context.Game.Hkmp, name);
            context.Transaction.Track(destination);
            using (Stream source = _package.Open(name))
            using (FileStream target = File.Create(destination))
            {
                source.CopyTo(target);
            }

            if (Hashing.Sha256(destination) != _package.Sha256(name))
            {
                throw new InvalidOperationException(Localizer.Get("error.hkmp.verify", name));
            }

            context.Log.Write(destination, new Message("log.hkmp.installed", HkmpPackage.Version));
        }

        return Task.CompletedTask;
    }
}
