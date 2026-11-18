using System.IO;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Saves a screenshot, so visual results can be reviewed without playing.
    /// </summary>
    public sealed class ScreenshotStep : IStep
    {
        private readonly string _path;

        public ScreenshotStep(string folder, string name)
        {
            _path = Path.Combine(folder, name + ".png");
        }

        public string Description => $"screenshot {Path.GetFileName(_path)}";

        public void Start()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }

            // Unity writes the file at the end of the frame, so the step waits for it to appear.
            ScreenCapture.CaptureScreenshot(_path);
        }

        public StepResult Poll() =>
            File.Exists(_path) ? StepResult.Succeeded($"{_path} in {Game.Scene}") : StepResult.Running;
    }
}
