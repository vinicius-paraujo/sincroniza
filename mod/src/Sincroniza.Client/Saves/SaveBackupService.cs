using System;
using System.IO;
using System.Linq;
using Modding;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Saves;
using UnityEngine;

namespace Sincroniza.Client.Saves
{
    /// <summary>
    /// Copies a save slot aside the first time it is loaded in a session, before the game or the mod writes to it.
    /// </summary>
    public sealed class SaveBackupService
    {
        // Kept next to the saves, so a player finds it where the game's own files are.
        private const string BackupFolder = "Sincroniza Backups";

        private readonly SaveBackupPlan _plan = new SaveBackupPlan();
        private readonly ILog _log;

        public SaveBackupService(ILog log)
        {
            _log = log;
        }

        public void Register()
        {
            // Raised right after the save is read and before anything is written back.
            ModHooks.SavegameLoadHook += OnSaveLoaded;
        }

        private void OnSaveLoaded(int slot)
        {
            if (!_plan.ShouldBackUp(slot))
            {
                return;
            }

            try
            {
                BackUp(slot);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A failed backup must not stop the player from playing; it is reported instead.
                _log.Error($"Could not back up save slot {slot}: {e.Message}");
            }
        }

        private void BackUp(int slot)
        {
            var saves = Application.persistentDataPath;
            var slotFolder = Path.Combine(Path.Combine(saves, BackupFolder), $"slot{slot}");
            var target = Path.Combine(slotFolder, SaveBackupPlan.FolderName(DateTime.Now));
            Directory.CreateDirectory(target);

            var copied = 0;
            foreach (var name in SaveBackupPlan.FilesOf(slot))
            {
                var source = Path.Combine(saves, name);
                if (File.Exists(source))
                {
                    File.Copy(source, Path.Combine(target, name), true);
                    copied++;
                }
            }

            foreach (var expired in SaveBackupPlan.Expired(Directory.GetDirectories(slotFolder).Select(Path.GetFileName)))
            {
                Directory.Delete(Path.Combine(slotFolder, expired), true);
            }

            _log.Info($"Backed up save slot {slot} ({copied} files).");
        }
    }
}
