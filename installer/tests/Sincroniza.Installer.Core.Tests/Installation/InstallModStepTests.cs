using System;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Installation.Steps;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Steam;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Installation;

public sealed class InstallModStepTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-modstep-" + Guid.NewGuid().ToString("N"));
    private readonly GamePaths _game;

    public InstallModStepTests()
    {
        _game = new GamePaths(_root);
        Directory.CreateDirectory(_game.Sincroniza);
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public async Task Updating_removes_the_old_skin_pack_and_keeps_the_downloaded_skins()
    {
        string pack = Path.Combine(_game.Sincroniza, "Skins", "clown");
        string cache = Path.Combine(_game.Sincroniza, "SkinCache", "files");
        Directory.CreateDirectory(pack);
        Directory.CreateDirectory(cache);
        File.WriteAllText(Path.Combine(pack, "Knight.png"), "old");
        File.WriteAllText(Path.Combine(cache, "abc.png"), "downloaded");

        await Run();

        Assert.False(Directory.Exists(Path.Combine(_game.Sincroniza, "Skins")));
        Assert.True(File.Exists(Path.Combine(cache, "abc.png")));
        Assert.True(new ModPackage().IsInstalledIn(_game.Sincroniza));
    }

    [Fact]
    public async Task Installing_without_an_old_pack_changes_nothing_else()
    {
        await Run();

        Assert.False(Directory.Exists(Path.Combine(_game.Sincroniza, "Skins")));
        Assert.True(new ModPackage().IsInstalledIn(_game.Sincroniza));
    }

    private Task Run()
    {
        var log = new InstallLog();
        var context = new InstallContext(_game, null, new Transaction(Path.Combine(_root, "backup"), log), log, Path.Combine(_root, "work"));
        return new InstallModStep(new ModPackage()).RunAsync(context);
    }
}
