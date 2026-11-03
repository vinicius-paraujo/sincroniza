using System;
using System.IO;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Logging;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Installation
{
    public sealed class TransactionTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        public TransactionTests() => Directory.CreateDirectory(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        private string Backups => Path.Combine(_folder, "transaction");

        [Fact]
        public void Rollback_restores_and_removes_the_backups()
        {
            var file = Path.Combine(_folder, "game.dll");
            File.WriteAllText(file, "original");
            var transaction = new Transaction(Backups, new InstallLog());

            transaction.Track(file);
            File.WriteAllText(file, "changed");
            transaction.Rollback();

            Assert.Equal("original", File.ReadAllText(file));
            Assert.False(Directory.Exists(Backups));
        }

        [Fact]
        public void A_failed_restore_keeps_the_original_copy()
        {
            var file = Path.Combine(_folder, "game.dll");
            File.WriteAllText(file, "original");
            var transaction = new Transaction(Backups, new InstallLog());

            transaction.Track(file);
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                transaction.Rollback();
            }

            Assert.Equal("original", File.ReadAllText(Directory.GetFiles(Backups)[0]));
        }
    }
}
