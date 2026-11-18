using Sincroniza.Client.Hero;
using UnityEngine;

namespace Sincroniza.Client.Connection
{
    /// <summary>
    /// Stops the whole game while the server is out of reach, so nothing happens that would then disagree with
    /// the server, and nothing is written to the save. Opening and closing the pause menu sets the time scale
    /// back, so the pause is reapplied every frame while it lasts.
    /// </summary>
    public sealed class GamePause
    {
        private readonly HeroFreeze _hero = new HeroFreeze();
        private bool _paused;
        private bool _savingWasDisabled;

        public bool Paused => _paused;

        public void Pause()
        {
            if (_paused) return;
            _paused = true;
            _hero.Freeze();
            var config = GameManager.instance != null ? GameManager.instance.gameConfig : null;
            if (config != null)
            {
                _savingWasDisabled = config.disableSaveGame;
                config.disableSaveGame = true;
            }

            Hold();
        }

        public void Hold()
        {
            if (_paused) Time.timeScale = 0f;
        }

        public void Resume()
        {
            if (!_paused) return;
            _paused = false;
            Time.timeScale = 1f;
            _hero.Unfreeze();
            var config = GameManager.instance != null ? GameManager.instance.gameConfig : null;
            if (config != null) config.disableSaveGame = _savingWasDisabled;
        }
    }
}
