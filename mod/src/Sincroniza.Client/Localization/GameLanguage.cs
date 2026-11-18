using Sincroniza.Core.Localization;
using GameLanguageCode = Language.LanguageCode;

namespace Sincroniza.Client.Localization
{
    /// <summary>
    /// Maps the language selected in the game to the mod's text files.
    /// </summary>
    public static class GameLanguage
    {
        public static string Current()
        {
            // The game's only Portuguese option is the Brazilian translation.
            return Language.Language.CurrentLanguage() == GameLanguageCode.PT
                ? LanguageCode.BrazilianPortuguese
                : LanguageCode.English;
        }
    }
}
