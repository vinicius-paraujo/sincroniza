using System;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Installation
{
    /// <summary>
    /// State shared by the steps of one installation run.
    /// </summary>
    public sealed class InstallContext
    {
        public InstallContext(GamePaths game, InstallationFacts facts, Transaction transaction, InstallLog log,
            string workFolder)
        {
            Game = game;
            Facts = facts;
            Transaction = transaction;
            Log = log;
            WorkFolder = workFolder;
        }

        public GamePaths Game { get; }
        public InstallationFacts Facts { get; }
        public Transaction Transaction { get; }
        public InstallLog Log { get; }
        public string WorkFolder { get; }

        /// <summary>One timestamp per run keeps all backup folders of the same installation together.</summary>
        public string Stamp { get; } = DateTime.Now.ToString("yyyyMMdd-HHmmss");

        /// <summary>Set by the download step and consumed by the API install step.</summary>
        public string ApiStagingFolder { get; set; }
    }
}
