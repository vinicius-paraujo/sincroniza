using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.ViewModels
{
    public enum InstallPhase
    {
        Setup,
        Installing,
        Done
    }

    public enum ButtonLook
    {
        Accent,
        Neutral,
        Busy,
        Disabled
    }

    public enum PrimaryIntent
    {
        None,
        Install,
        Recheck,
        Elevate,
        Reinstall,
        Advance
    }

    /// <summary>
    /// The primary button changes meaning with the state; keeping that mapping here leaves the view model about flow only.
    /// </summary>
    public sealed class PrimaryButton
    {
        private readonly Message _label;

        private PrimaryButton(PrimaryIntent intent, Message label, ButtonLook look)
        {
            Intent = intent;
            _label = label;
            Look = look;
        }

        public PrimaryIntent Intent { get; }
        public string Label => _label.ToString();
        public ButtonLook Look { get; }
        public bool IsEnabled => Intent != PrimaryIntent.None;

        public static PrimaryButton For(Diagnosis diagnosis, InstallPhase phase, int percent, bool confirmed)
        {
            switch (phase)
            {
                case InstallPhase.Installing:
                    return Make(PrimaryIntent.None, new Message("ui.button.installing", percent), ButtonLook.Busy);
                case InstallPhase.Done:
                    return Make(PrimaryIntent.Advance, "ui.button.advance", ButtonLook.Accent);
            }

            switch (diagnosis.State)
            {
                case InstallState.E0NotFound:
                case InstallState.E1Unsupported:
                    return Make(PrimaryIntent.None, "ui.button.install", ButtonLook.Disabled);
                case InstallState.E2WrongGameVersion:
                case InstallState.E10ProcessOpen:
                    return Make(PrimaryIntent.Recheck, "ui.button.recheck", ButtonLook.Neutral);
                case InstallState.E11NoPermission:
                    return Make(PrimaryIntent.Elevate, "ui.button.elevate", ButtonLook.Neutral);
            }

            if (diagnosis.Actions.Count == 0)
            {
                return Make(PrimaryIntent.Reinstall, "ui.button.reinstall", ButtonLook.Neutral);
            }

            var label = diagnosis.Facts.Mod == ModStatus.Missing ? "ui.button.install" : "ui.button.update";
            return diagnosis.RequiresConfirmation && !confirmed
                ? Make(PrimaryIntent.None, label, ButtonLook.Disabled)
                : Make(PrimaryIntent.Install, label, ButtonLook.Accent);
        }

        private static PrimaryButton Make(PrimaryIntent intent, string key, ButtonLook look) =>
            new PrimaryButton(intent, new Message(key), look);

        private static PrimaryButton Make(PrimaryIntent intent, Message label, ButtonLook look) =>
            new PrimaryButton(intent, label, look);
    }
}
