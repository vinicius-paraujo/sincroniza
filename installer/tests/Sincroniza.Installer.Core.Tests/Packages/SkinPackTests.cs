using System;
using System.IO;
using System.IO.Compression;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Steam;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Packages;

public sealed class SkinPackTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-skinpack-" + Guid.NewGuid().ToString("N"));

    public SkinPackTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void A_complete_pack_is_accepted_and_an_unknown_hash_is_not_official()
    {
        var pack = SkinPack.Inspect(Zip("Skins/pack.json", "Skins/CREDITS.txt", "Skins/clown/skin.json", "Skins/clown/Knight.png", "Skins/clown/Sprint.png"), out Message problem);
        Assert.Null(problem);
        Assert.Equal(new[] { "clown" }, pack.Skins);
        Assert.False(pack.IsOfficial);
        Assert.Null(pack.OfficialVersion);
    }

    [Fact]
    public void A_skin_may_bring_its_own_preview()
    {
        var pack = SkinPack.Inspect(Zip("Skins/clown/skin.json", "Skins/clown/Knight.png", "Skins/clown/Sprint.png", "Skins/clown/Preview.png"), out Message problem);
        Assert.Null(problem);
        Assert.Equal(new[] { "clown" }, pack.Skins);
    }

    [Theory]
    [InlineData("Skins/../evil.dll")]
    [InlineData("Skins/clown/../../evil.dll")]
    [InlineData("Skins/clown/run.exe")]
    [InlineData("Other/clown/Knight.png")]
    [InlineData("Skins/Clown/Knight.png")]
    [InlineData("Skins/clown/deep/Knight.png")]
    public void Anything_outside_the_expected_layout_is_refused(string entry)
    {
        Assert.Null(SkinPack.Inspect(Zip("Skins/clown/skin.json", "Skins/clown/Knight.png", "Skins/clown/Sprint.png", entry), out Message problem));
        Assert.Equal("skins.pack.unexpected", problem.Key);
    }

    [Fact]
    public void A_skin_without_both_sheets_and_its_description_is_refused()
    {
        Assert.Null(SkinPack.Inspect(Zip("Skins/clown/skin.json", "Skins/clown/Knight.png"), out Message problem));
        Assert.Equal("skins.pack.incomplete", problem.Key);
    }

    [Fact]
    public void A_pack_without_skins_or_a_file_that_is_not_a_zip_is_refused()
    {
        Assert.Null(SkinPack.Inspect(Zip("Skins/pack.json"), out Message empty));
        Assert.Equal("skins.pack.empty", empty.Key);
        string text = Path.Combine(_folder, "not-a-zip.zip");
        File.WriteAllText(text, "hello");
        Assert.Null(SkinPack.Inspect(text, out Message unreadable));
        Assert.Equal("skins.pack.unreadable", unreadable.Key);
    }

    [Fact]
    public void Installing_replaces_the_whole_folder_so_a_removed_skin_leaves_the_game()
    {
        var game = new GamePaths(Path.Combine(_folder, "game"));
        string skins = Path.Combine(game.Sincroniza, SkinPack.FolderName);
        Directory.CreateDirectory(Path.Combine(skins, "chara"));
        File.WriteAllText(Path.Combine(skins, "chara", "skin.json"), "{}");

        var pack = SkinPack.Inspect(Zip("Skins/pack.json", "Skins/clown/skin.json", "Skins/clown/Knight.png", "Skins/clown/Sprint.png"), out _);
        pack.Install(game, new InstallLog());

        Assert.True(File.Exists(Path.Combine(skins, "clown", "Knight.png")));
        Assert.True(File.Exists(Path.Combine(skins, "pack.json")));
        Assert.False(Directory.Exists(Path.Combine(skins, "chara")));
        Assert.False(Directory.Exists(skins + ".incoming"));
        Assert.False(Directory.Exists(skins + ".previous"));
    }

    [Fact]
    public void A_failed_install_keeps_the_previous_pack()
    {
        var game = new GamePaths(Path.Combine(_folder, "game"));
        string skins = Path.Combine(game.Sincroniza, SkinPack.FolderName);
        Directory.CreateDirectory(Path.Combine(skins, "chara"));
        string archive = Zip("Skins/clown/skin.json", "Skins/clown/Knight.png", "Skins/clown/Sprint.png");
        var pack = SkinPack.Inspect(archive, out _);
        File.Delete(archive);

        Assert.ThrowsAny<IOException>(() => pack.Install(game, new InstallLog()));
        Assert.True(Directory.Exists(Path.Combine(skins, "chara")));
        Assert.False(Directory.Exists(skins + ".incoming"));
    }

    private string Zip(params string[] entries)
    {
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".zip");
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (string entry in entries)
            {
                using (var writer = new StreamWriter(archive.CreateEntry(entry).Open())) writer.Write(entry);
            }
        }

        return path;
    }
}
