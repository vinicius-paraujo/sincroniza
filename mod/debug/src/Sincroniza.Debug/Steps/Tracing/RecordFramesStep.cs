using System.IO;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Starts saving one numbered screenshot per frame for a while, in the background, so the steps that follow
/// can be turned into a video. The game runs at a fixed capture rate meanwhile, so every frame stands for the
/// same time however long saving it takes.
/// </summary>
public sealed class RecordFramesStep : IStep
{
    private readonly string _folder;
    private readonly float _seconds;
    private readonly int _framesPerSecond;

    public RecordFramesStep(string outputFolder, string name, float seconds, int framesPerSecond)
    {
        _folder = Path.Combine(outputFolder, name);
        _seconds = seconds;
        _framesPerSecond = framesPerSecond;
    }

    public string Description => $"record {_seconds} s at {_framesPerSecond} frames/s into {Path.GetFileName(_folder)}";

    public void Start()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        Directory.CreateDirectory(_folder);
        FrameRecorder recorder = new GameObject("Sincroniza Debug Frame Recorder").AddComponent<FrameRecorder>();
        Object.DontDestroyOnLoad(recorder.gameObject);
        recorder.Begin(_folder, Mathf.RoundToInt(_seconds * _framesPerSecond), _framesPerSecond);
    }

    public StepResult Poll() => StepResult.Succeeded($"recording into {_folder}");

    private sealed class FrameRecorder : MonoBehaviour
    {
        private string _folder;
        private int _remaining;
        private int _index;

        public void Begin(string folder, int frames, int framesPerSecond)
        {
            _folder = folder;
            _remaining = frames;
            Time.captureFramerate = framesPerSecond;
        }

        private void Update()
        {
            if (_remaining-- <= 0)
            {
                Time.captureFramerate = 0;
                Destroy(gameObject);
                return;
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, $"{_index++:D5}.png"));
        }
    }
}
