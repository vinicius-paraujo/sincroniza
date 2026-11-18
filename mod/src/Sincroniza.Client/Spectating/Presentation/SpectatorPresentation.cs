using Hkmp.Api.Client;
using Sincroniza.Core.Localization;

namespace Sincroniza.Client.Spectating.Presentation
{
    // What the spectator sees and hears, so SpectatorClient only decides when each moment happens.
    public sealed class SpectatorPresentation
    {
        private const float EntrySeconds = 0.9f;
        private const float FarSwitchSeconds = 0.45f;

        private readonly SpectatorIndicator _indicator;
        private readonly DreamVignette _vignette;
        private readonly WhiteFade _white;
        private readonly DreamNailSound _sound = new DreamNailSound();
        private readonly SpectatorScreenClutter _clutter;

        public SpectatorPresentation(IClientManager manager, Localizer texts)
        {
            _indicator = SpectatorIndicator.Create(texts.Get("spectator.watching"));
            _vignette = DreamVignette.Create();
            _white = WhiteFade.Create();
            _clutter = new SpectatorScreenClutter(manager);
        }

        public bool Gone => _indicator.Hidden && _vignette.Hidden;

        public void Enter(string watched)
        {
            _sound.Play();
            _white.ClearFromWhite(EntrySeconds);
            _vignette.Show();
            _indicator.Show(watched);
            _clutter.Hide();
        }

        // A nearby player is reached by the camera sliding; a distant one behind a quick white veil.
        public void Switch(string watched, int direction, bool far)
        {
            if (far) _white.ClearFromWhite(FarSwitchSeconds);
            _indicator.Switch(watched, direction);
        }

        public void Keep() => _clutter.Keep();

        public void Exit()
        {
            _vignette.Hide();
            _indicator.Hide();
        }

        public void Restore()
        {
            Exit();
            _clutter.Restore();
        }
    }
}
