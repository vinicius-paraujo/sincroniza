using System;
using System.IO;
using Sincroniza.Core.Logging;
using Xunit;

namespace Sincroniza.Core.Tests.Logging {
    public class FileLogTests : IDisposable {
        private readonly string _path = Path.Combine(Path.GetTempPath(), "sincroniza-log-" + Guid.NewGuid().ToString("N") + ".log");

        public void Dispose() {
            if (File.Exists(_path)) File.Delete(_path);
        }

        [Fact]
        public void Starts_a_fresh_file_for_the_session() {
            File.WriteAllText(_path, "previous session");
            FileLog.For(_path);
            Assert.Equal(string.Empty, File.ReadAllText(_path));
        }

        [Fact]
        public void Writes_time_level_and_message_on_one_line() {
            var log = FileLog.For(_path, () => new DateTime(2026, 10, 20, 18, 54, 3, 120));
            log.Warn("Player 1 sent an unreadable version.");
            Assert.Equal("18:54:03.120 [WARN] Player 1 sent an unreadable version." + Environment.NewLine,
                File.ReadAllText(_path));
        }

        [Fact]
        public void The_same_path_shares_one_log_so_client_and_server_do_not_erase_each_other() {
            FileLog.For(_path).Info("client");
            FileLog.For(_path).Info("server");
            var lines = File.ReadAllLines(_path);
            Assert.Equal(2, lines.Length);
        }
    }
}
