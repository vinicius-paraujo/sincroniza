using GlobalEnums;
using Sincroniza.Client.Visuals;

namespace Sincroniza.Client.Skins;

/// <summary>
/// Whether the player is in control of the knight: in play, fights included, but not while a room loads, the
/// game is paused, or a dialogue, a shop, the inventory or the map holds the knight still.
/// </summary>
internal static class PlayableMoment
{
    public static bool Now()
    {
        GameManager game = GameManager.instance;
        HeroController hero = HeroController.instance;
        return LiveObject.Exists(game) && LiveObject.Exists(hero)
            && game.gameState == GameState.PLAYING && !game.isPaused && !game.IsInSceneTransition
            && hero.acceptingInput && !hero.controlReqlinquished;
    }
}
