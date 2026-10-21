using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Domain
{
    /// <summary>
    /// Every change the installer makes is represented here first, so the user can see it before it runs.
    /// </summary>
    public sealed class PlannedAction
    {
        public PlannedAction(ActionKind kind, Message label, Message detail, bool isOptional = false)
        {
            Kind = kind;
            Label = label;
            Detail = detail;
            IsOptional = isOptional;
        }

        public ActionKind Kind { get; }
        public Message Label { get; }
        public Message Detail { get; }

        /// <summary>Only backups of mods are optional; game originals are always kept so the install can be undone.</summary>
        public bool IsOptional { get; }
    }
}
