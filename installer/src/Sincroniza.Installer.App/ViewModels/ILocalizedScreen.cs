namespace Sincroniza.Installer.App.ViewModels
{
    /// <summary>
    /// Screens build some texts from data (versions, paths, counts), which a static binding cannot refresh,
    /// so they recompute them when the language changes.
    /// </summary>
    public interface ILocalizedScreen
    {
        void RefreshTexts();
    }
}
