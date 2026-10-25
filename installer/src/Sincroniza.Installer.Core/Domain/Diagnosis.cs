using System.Collections.Generic;
using System.Linq;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Domain
{
    public sealed class Diagnosis
    {
        public Diagnosis(InstallationFacts facts, InstallState state, Message situation,
            IReadOnlyList<Message> blockSteps, IReadOnlyList<PlannedAction> actions)
        {
            Facts = facts;
            State = state;
            Situation = situation;
            BlockSteps = blockSteps;
            Actions = actions;
        }

        public InstallationFacts Facts { get; }
        public InstallState State { get; }
        public Message Situation { get; }
        public IReadOnlyList<Message> BlockSteps { get; }
        public IReadOnlyList<PlannedAction> Actions { get; }

        public bool IsBlocked => BlockSteps.Count > 0;
        public bool RequiresConfirmation => State == InstallState.E9UnknownHkmp;
        public bool HasOptionalBackup => Actions.Any(a => a.IsOptional);
        public bool IsInstalled => State == InstallState.E8UpToDate && Facts.Mod == ModStatus.UpToDate;
    }
}
