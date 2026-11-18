using System;
using System.Linq;
using Sincroniza.Core.Saves;
using Xunit;

namespace Sincroniza.Core.Tests.Saves
{
    public class SaveBackupPlanTests
    {
        [Fact]
        public void The_first_slot_uses_the_game_name_without_a_number()
        {
            Assert.Equal(new[] { "user.dat", "user0.modded.json" }, SaveBackupPlan.FilesOf(0));
        }

        [Fact]
        public void Other_slots_carry_their_number()
        {
            Assert.Equal(new[] { "user3.dat", "user3.modded.json" }, SaveBackupPlan.FilesOf(3));
        }

        [Fact]
        public void Each_slot_is_backed_up_once_per_session()
        {
            var plan = new SaveBackupPlan();
            Assert.True(plan.ShouldBackUp(1));
            Assert.False(plan.ShouldBackUp(1));
            Assert.True(plan.ShouldBackUp(2));
        }

        [Fact]
        public void Folder_names_sort_in_time_order()
        {
            var earlier = SaveBackupPlan.FolderName(new DateTime(2026, 10, 20, 9, 5, 0));
            var later = SaveBackupPlan.FolderName(new DateTime(2026, 10, 20, 19, 0, 0));
            Assert.Equal("2026-10-20_09-05-00", earlier);
            Assert.True(string.CompareOrdinal(earlier, later) < 0);
        }

        [Fact]
        public void Keeps_only_the_newest_backups()
        {
            var folders = Enumerable.Range(1, 7)
                .Select(day => SaveBackupPlan.FolderName(new DateTime(2026, 10, day, 12, 0, 0)))
                .ToList();

            var expired = SaveBackupPlan.Expired(folders);

            Assert.Equal(new[] { "2026-10-02_12-00-00", "2026-10-01_12-00-00" }, expired);
        }

        [Fact]
        public void Nothing_expires_below_the_limit()
        {
            Assert.Empty(SaveBackupPlan.Expired(new[] { "2026-10-20_12-00-00" }));
        }

        [Fact]
        public void Folders_that_are_not_backups_are_never_deleted()
        {
            var folders = Enumerable.Range(1, 6)
                .Select(day => SaveBackupPlan.FolderName(new DateTime(2026, 10, day, 12, 0, 0)))
                .Concat(new[] { "notes", "my copy" })
                .ToList();

            var expired = SaveBackupPlan.Expired(folders);

            Assert.Equal(new[] { "2026-10-01_12-00-00" }, expired);
        }
    }
}
