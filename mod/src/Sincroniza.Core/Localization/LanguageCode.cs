namespace Sincroniza.Core.Localization
{
    /// <summary>
    /// The languages the mod ships texts for, identified by their resource file names.
    /// </summary>
    public static class LanguageCode
    {
        public const string English = "en";
        public const string BrazilianPortuguese = "pt-BR";

        /// <summary>English is complete by definition, so every lookup ends there.</summary>
        public const string Fallback = English;
    }
}
