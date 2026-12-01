using System;
using System.IO;
using System.Linq;
using Sincroniza.Core.Logging;
using Xunit;

namespace Sincroniza.Core.Tests.Logging;

public class FileLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-logs-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTime Start = new DateTime(2026, 10, 20, 18, 54, 3, 120);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private FileLog Log(DateTime? at = null) => FileLog.Create(_folder, () => at ?? Start);

    [Fact]
    public void Each_session_gets_a_file_named_after_its_start()
    {
        FileLog log = Log();
        Assert.Equal("2026-10-20_185403.log", Path.GetFileName(log.CurrentPath));
        Assert.Equal(string.Empty, File.ReadAllText(log.CurrentPath));
    }

    [Fact]
    public void Writes_time_level_context_and_message_on_one_line()
    {
        FileLog log = Log();
        log.Context = () => "Fungus1_22 host";
        log.Warn("Player 1 sent an unreadable version.");
        Assert.Equal("18:54:03.120 WARN  Fungus1_22 host Player 1 sent an unreadable version." + Environment.NewLine,
            File.ReadAllText(log.CurrentPath));
    }

    [Fact]
    public void A_line_without_context_shows_a_dash_and_a_failing_context_does_not_break_logging()
    {
        FileLog log = Log();
        log.Info("menu");
        log.Context = () => throw new InvalidOperationException();
        log.Info("loading");
        Assert.All(File.ReadAllLines(log.CurrentPath), line => Assert.Contains(" - ", line));
    }

    [Fact]
    public void Only_the_last_ten_sessions_are_kept()
    {
        for (int i = 0; i < 12; i++) Log(Start.AddMinutes(i));
        string[] names = Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n).ToArray();
        Assert.Equal(FileLog.KeptSessions, names.Length);
        Assert.Equal("2026-10-20_185603.log", names[0]);
    }

    [Fact]
    public void The_player_name_is_added_to_the_file_without_losing_lines()
    {
        FileLog log = Log();
        log.Info("before");
        log.Label("Lia /../x");
        log.Info("after");
        Assert.Equal("2026-10-20_185403_Liax.log", Path.GetFileName(log.CurrentPath));
        Assert.Equal(2, File.ReadAllLines(log.CurrentPath).Length);
    }

    [Fact]
    public void A_long_session_keeps_every_line()
    {
        FileLog log = Log();
        string detail = new string('x', 4096);
        for (int i = 0; i < 2000; i++) log.Info(detail);
        Assert.Equal(2000, File.ReadAllLines(log.CurrentPath).Length);
    }
}
