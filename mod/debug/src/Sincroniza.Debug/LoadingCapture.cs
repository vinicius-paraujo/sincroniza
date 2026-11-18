using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sincroniza.Debug
{
    /// <summary>
    /// Takes screenshots at a fixed interval from the moment the mods are constructed, so the loading screen,
    /// which ends before any scenario can run, can be checked without watching the game.
    /// Enabled with --sincroniza-capture-loading=&lt;folder&gt;.
    /// </summary>
    public sealed class LoadingCapture : MonoBehaviour
    {
        private const string Argument = "--sincroniza-capture-loading=";
        private const float IntervalSeconds = 1.5f;
        private const float TotalSeconds = 24f;

        private string _folder;
        private float _elapsed;
        private float _next;
        private int _count;

        public static void StartIfRequested(string[] args)
        {
            var argument = args.FirstOrDefault(arg => arg.StartsWith(Argument, StringComparison.Ordinal));
            if (argument == null)
            {
                return;
            }

            var host = new GameObject("Sincroniza Loading Capture");
            DontDestroyOnLoad(host);
            var capture = host.AddComponent<LoadingCapture>();
            capture._folder = argument.Substring(Argument.Length).Trim('"');
            Directory.CreateDirectory(capture._folder);
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _next)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(_folder, $"loading-{_count++:00}.png"));
                _next += IntervalSeconds;
            }

            if (_elapsed > TotalSeconds)
            {
                Destroy(gameObject);
            }
        }
    }
}
