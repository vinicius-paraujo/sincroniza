using System;
using Sincroniza.Core.Loading;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Loading {
    /// <summary>
    /// Waits for the Modding API's preload bar, shows the Sincroniza screen over it while it lasts and fades
    /// out when the API removes it. If the bar never shows up, or anything fails, the screen goes away and
    /// the API's own bar is left untouched.
    /// </summary>
    public sealed class LoadingScreenTakeover : MonoBehaviour {
        // The API creates its bar a few frames after the mods are constructed.
        private const float SearchSeconds = 5f;
        private const float FadeSeconds = 0.7f;

        private readonly SmoothProgress _progress = new SmoothProgress();
        private ILog _log;
        private string _name;
        private Func<Sprite> _mascot;
        private Type _barType;
        private PreloadBar _bar;
        private LoadingScreen _screen;
        private float _searching;
        private float _fading;

        public static void Begin(string name, Func<Sprite> mascot, ILog log) {
            var barType = PreloadBar.ReadableType();
            if (barType == null) {
                log.Warn("The Modding API has no preload bar this version can read; keeping the API's own.");
                return;
            }

            var host = new GameObject("Sincroniza Loading Takeover");
            DontDestroyOnLoad(host);
            var takeover = host.AddComponent<LoadingScreenTakeover>();
            takeover._name = name;
            takeover._mascot = mascot;
            takeover._log = log;
            takeover._barType = barType;
        }

        private void Update() {
            try {
                Step(Time.unscaledDeltaTime);
            } catch (Exception e) {
                _log.Error($"Loading screen failed, showing the API's own bar: {e}");
                Finish();
            }
        }

        private void Step(float delta) {
            if (_bar == null) {
                Search(delta);
                return;
            }

            _progress.Advance(_bar.Progress, delta);
            _screen.Show(_progress.Shown);

            if (!_bar.Alive) {
                FadeOut(delta);
            }
        }

        private void Search(float delta) {
            _bar = PreloadBar.TryFind(_barType);
            if (_bar != null) {
                _screen = LoadingScreen.Create(_name, _mascot());
                return;
            }

            _searching += delta;
            if (_searching > SearchSeconds) {
                // Without preloads the API shows no bar, and there is nothing to replace.
                Finish();
            }
        }

        private void FadeOut(float delta) {
            _fading += delta;
            _screen.Alpha = 1f - Mathf.Clamp01(_fading / FadeSeconds);
            if (_fading >= FadeSeconds) {
                Finish();
            }
        }

        private void Finish() {
            if (_screen != null) {
                Destroy(_screen.gameObject);
            }

            Destroy(gameObject);
        }
    }
}
