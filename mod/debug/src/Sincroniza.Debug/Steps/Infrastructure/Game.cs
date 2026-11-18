namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Read-only questions about the running game, shared by the steps.
    /// </summary>
    internal static class Game
    {
        /// <summary>
        /// The title menu is showing and accepts a save to load. The game state alone turns to MAIN_MENU
        /// before the menu finishes appearing, which is too early.
        /// </summary>
        public static bool AtMainMenu
        {
            get
            {
                var ui = UIManager.instance;
                return GameManager.instance != null && ui != null
                       && GameManager.instance.gameState == GlobalEnums.GameState.MAIN_MENU
                       && ui.uiState == GlobalEnums.UIState.MAIN_MENU_HOME
                       && ui.menuState == GlobalEnums.MainMenuState.MAIN_MENU;
            }
        }

        /// <summary>A one-line summary of where the game is, for reports.</summary>
        public static string Describe()
        {
            var gm = GameManager.instance;
            var ui = UIManager.instance;
            var hero = HeroController.instance;
            return $"game {(gm != null ? gm.gameState.ToString() : "none")}, " +
                   $"ui {(ui != null ? ui.uiState + "/" + ui.menuState : "none")}, " +
                   $"scene {Scene ?? "none"}, hero {(hero == null ? "none" : (hero.acceptingInput ? "in control" : "busy") + $" on layer {hero.gameObject.layer}")}";
        }

        /// <summary>
        /// A save is running and the knight is in a room, even if it is sitting at a bench.
        /// </summary>
        public static bool InGame
        {
            get
            {
                var gm = GameManager.instance;
                var ui = UIManager.instance;
                var hero = HeroController.instance;
                return gm != null && ui != null && hero != null
                       && gm.gameState == GlobalEnums.GameState.PLAYING
                       && ui.uiState == GlobalEnums.UIState.PLAYING
                       && !gm.IsInSceneTransition
                       && !hero.cState.transitioning;
            }
        }

        /// <summary>The knight is in a room and the player could move it.</summary>
        public static bool InControl
        {
            get
            {
                var gm = GameManager.instance;
                var hero = HeroController.instance;
                return gm != null && hero != null
                       && gm.gameState == GlobalEnums.GameState.PLAYING
                       && !gm.IsInSceneTransition
                       && hero.acceptingInput
                       && !hero.cState.transitioning;
            }
        }

        /// <summary>
        /// The room actually loaded. The game's own scene name changes when a transition starts, before
        /// the new room exists, so the active Unity scene is the reliable answer.
        /// </summary>
        public static string Scene => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    }
}
