using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Core.Saves
{
    /// <summary>
    /// Decides what a save backup contains, how it is named and which old backups are removed.
    /// </summary>
    public sealed class SaveBackupPlan
    {
        public const int KeptPerSlot = 5;
        private const string StampFormat = "yyyy-MM-dd_HH-mm-ss";

        private readonly HashSet<int> _backedUpThisSession = new HashSet<int>();

        /// <summary>
        /// The files that make up a save slot: the game's save and the Modding API's data for that slot.
        /// </summary>
        public static IReadOnlyList<string> FilesOf(int slot)
        {
            // The game names the first slot without a number.
            var game = slot == 0 ? "user.dat" : $"user{slot}.dat";
            return new[] { game, $"user{slot}.modded.json" };
        }

        /// <summary>
        /// Whether the slot still needs a backup in this session. Only the first load is backed up,
        /// because later loads already contain changes made while the mod was running.
        /// </summary>
        public bool ShouldBackUp(int slot) => _backedUpThisSession.Add(slot);

        public static string FolderName(DateTime time) => time.ToString(StampFormat, CultureInfo.InvariantCulture);

        /// <summary>
        /// The existing backup folders to delete so that only the newest ones remain, counting the one just made.
        /// Folders whose names are not backup stamps are never touched.
        /// </summary>
        public static IReadOnlyList<string> Expired(IEnumerable<string> existingFolders)
        {
            return existingFolders
                .Where(IsStamp)
                .OrderByDescending(name => name, StringComparer.Ordinal)
                .Skip(KeptPerSlot)
                .ToList();
        }

        private static bool IsStamp(string name) =>
            DateTime.TryParseExact(name, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }
}
