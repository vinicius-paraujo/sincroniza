using System;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Switches the game language for this session only, as the options menu does but without saving the
    /// settings: the next start goes back to the player's own language.
    /// </summary>
    public sealed class SetLanguageStep : IStep {
        private readonly string _code;

        public SetLanguageStep(string code) { _code = code; }

        public string Description => $"switch the game language to {_code} for this session";
        public void Start() { }

        public StepResult Poll() {
            var game = GameManager.instance;
            if (game == null) return StepResult.Waiting("waiting for the game manager");
            var code = (Language.LanguageCode) Enum.Parse(typeof(Language.LanguageCode), _code);
            game.gameSettings.gameLanguage = (GlobalEnums.SupportedLanguages) Enum.Parse(typeof(GlobalEnums.SupportedLanguages), _code);
            Language.Language.SwitchLanguage(code);
            game.RefreshLocalization();
            return Language.Language.CurrentLanguage() == code
                ? StepResult.Succeeded($"game language {code}")
                : StepResult.Failed($"game language stayed {Language.Language.CurrentLanguage()}");
        }
    }
}
