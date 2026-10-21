using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Steam;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation
{
    public sealed class Installer
    {
        private readonly IReadOnlyDictionary<ActionKind, IInstallStep> _steps;
        private readonly InstallLog _log;

        public Installer(IEnumerable<IInstallStep> steps, InstallLog log)
        {
            _steps = steps.ToDictionary(s => s.Kind);
            _log = log;
        }

        /// <param name="onActionStarted">Receives the index of the action that is about to run, for progress display.</param>
        public async Task RunAsync(Diagnosis diagnosis, bool includeOptional, Action<int> onActionStarted)
        {
            var actions = Selected(diagnosis, includeOptional);
            var game = new GamePaths(diagnosis.Facts.GameFolder);
            var workFolder = Path.Combine(Path.GetTempPath(), "Sincroniza-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workFolder);

            // The log becomes a file only now, because inspection must not leave anything on disk.
            _log.PersistTo(game.Root);
            var transaction = new Transaction(Path.Combine(game.Root, "Sincroniza-transacao"), _log);
            var context = new InstallContext(game, diagnosis.Facts, transaction, _log, workFolder);

            try
            {
                for (var i = 0; i < actions.Count; i++)
                {
                    onActionStarted(i);
                    await _steps[actions[i].Kind].RunAsync(context).ConfigureAwait(false);
                }

                transaction.Commit();
            }
            catch (Exception ex)
            {
                _log.Error(game.Root, Localizer.Get("log.install.aborted", ex.Message));
                transaction.Rollback();
                throw;
            }
            finally
            {
                Directory.Delete(workFolder, true);
            }
        }

        public static IReadOnlyList<PlannedAction> Selected(Diagnosis diagnosis, bool includeOptional) =>
            diagnosis.Actions.Where(a => includeOptional || !a.IsOptional).ToList();
    }
}
