using System;
using System.IO;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class SelfReplacementTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-self-" + Guid.NewGuid().ToString("N"));
    private readonly string _installer;
    private readonly string _staging;
    private readonly InstallLog _log = new InstallLog();

    public SelfReplacementTests()
    {
        _installer = Path.Combine(_root, "installer");
        _staging = Path.Combine(_root, "staging");
        Write(_installer, "Sincroniza.exe", "old exe");
        Write(_installer, "Sincroniza.exe.config", "old config");
        Write(_installer, "payload/Sincroniza.Core.dll", "old core");
        Write(_installer, "Sincroniza.settings.json", "{\"language\":\"pt-BR\"}");
        Write(_staging, "Sincroniza.exe", "new exe");
        Write(_staging, "Sincroniza.exe.config", "new config");
        Write(_staging, "payload/Sincroniza.Core.dll", "new core");
        Write(_staging, "payload/New.dll", "new file");
    }

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, true);
    }

    private static void Write(string folder, string relative, string content)
    {
        string path = Path.Combine(folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, content);
    }

    private string Read(string relative) => File.ReadAllText(Path.Combine(_installer, relative));

    // Tests run inside the system's temporary folder, which the real replacement refuses on purpose.
    private SelfReplacement Replacement() => new SelfReplacement(_log, Path.Combine(_root, "system-temp"));

    [Fact]
    public void Puts_every_new_file_in_place_and_sets_the_old_ones_aside()
    {
        Replacement().Replace(_staging, _installer);

        Assert.Equal("new exe", Read("Sincroniza.exe"));
        Assert.Equal("new core", Read("payload/Sincroniza.Core.dll"));
        Assert.Equal("new file", Read("payload/New.dll"));
        Assert.Equal("old exe", Read("Sincroniza.exe.old"));
        Assert.Equal("old core", Read("payload/Sincroniza.Core.dll.old"));
    }

    [Fact]
    public void Keeps_files_that_are_not_part_of_the_package()
    {
        Replacement().Replace(_staging, _installer);

        Assert.Equal("{\"language\":\"pt-BR\"}", Read("Sincroniza.settings.json"));
    }

    [Fact]
    public void Restores_every_file_when_a_move_fails()
    {
        // A read-only leftover from an earlier update cannot be deleted, so the move of that file fails midway.
        Write(_installer, "payload/Sincroniza.Core.dll.old", "stuck");
        File.SetAttributes(Path.Combine(_installer, "payload/Sincroniza.Core.dll.old"), FileAttributes.ReadOnly);

        Assert.ThrowsAny<Exception>(() => Replacement().Replace(_staging, _installer));

        Assert.Equal("old exe", Read("Sincroniza.exe"));
        Assert.Equal("old config", Read("Sincroniza.exe.config"));
        Assert.Equal("old core", Read("payload/Sincroniza.Core.dll"));
        Assert.False(File.Exists(Path.Combine(_installer, "Sincroniza.exe.old")));
        Assert.Contains(_installer, _log.Text);
    }

    [Fact]
    public void A_writable_folder_can_be_replaced()
    {
        Assert.True(Replacement().CanReplace(_installer));
    }

    [Fact]
    public void A_folder_inside_the_temporary_folder_cannot_be_replaced()
    {
        Assert.False(new SelfReplacement(_log, _root).CanReplace(_installer));
    }

    [Fact]
    public void A_folder_whose_files_cannot_be_written_cannot_be_replaced()
    {
        File.SetAttributes(Path.Combine(_installer, "Sincroniza.exe.config"), FileAttributes.ReadOnly);

        Assert.False(Replacement().CanReplace(_installer));
    }

    [Fact]
    public void Cleanup_removes_only_files_set_aside_by_an_update()
    {
        Replacement().Replace(_staging, _installer);
        Write(_installer, "notes.old", "not ours: nothing named notes sits next to it");

        new LeftoverCleanup(_log).Run(_installer);

        Assert.False(File.Exists(Path.Combine(_installer, "Sincroniza.exe.old")));
        Assert.False(File.Exists(Path.Combine(_installer, "payload/Sincroniza.Core.dll.old")));
        Assert.True(File.Exists(Path.Combine(_installer, "notes.old")));
        Assert.Equal("new exe", Read("Sincroniza.exe"));
    }

    [Fact]
    public void Cleanup_tolerates_a_file_that_cannot_be_removed_yet()
    {
        Replacement().Replace(_staging, _installer);
        string held = Path.Combine(_installer, "Sincroniza.exe.old");

        using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            new LeftoverCleanup(_log).Run(_installer);
        }

        Assert.True(File.Exists(held));
        Assert.False(File.Exists(Path.Combine(_installer, "payload/Sincroniza.Core.dll.old")));
    }
}
