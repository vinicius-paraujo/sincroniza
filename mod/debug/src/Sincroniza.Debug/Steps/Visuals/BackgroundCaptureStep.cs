using System.Collections.Generic;
using System.IO;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Saves the main menu's background alone, three times the window's size, for mockups: every canvas and the
/// title are hidden for the capture and shown again once the file exists.
/// </summary>
public sealed class BackgroundCaptureStep : IStep
{
    private const int Scale = 3;
    private readonly string _path;
    private readonly List<Behaviour> _hidden = new List<Behaviour>();
    private readonly List<GameObject> _hiddenObjects = new List<GameObject>();
    private int _frames;

    public BackgroundCaptureStep(string folder, string name) => _path = Path.Combine(folder, name + ".png");

    public string Description => $"background capture {Path.GetFileName(_path)}";

    public void Start()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path));
        if (File.Exists(_path)) File.Delete(_path);
        foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>())
            if (canvas.enabled) { canvas.enabled = false; _hidden.Add(canvas); }
        GameObject title = MenuStyles.Instance?.title?.gameObject;
        if (title != null && title.activeSelf) { title.SetActive(false); _hiddenObjects.Add(title); }
        // The Modding API draws the mod versions in a corner every frame.
        foreach (MonoBehaviour drawn in Object.FindObjectsOfType<MonoBehaviour>())
            if (drawn.enabled && drawn.GetType().Name.Contains("VersionDraw")) { drawn.enabled = false; _hidden.Add(drawn); }
    }

    public StepResult Poll()
    {
        // One frame passes with the interface hidden before Unity is asked for the image.
        if (_frames++ == 1) ScreenCapture.CaptureScreenshot(_path, Scale);
        if (!File.Exists(_path)) return StepResult.Running;
        foreach (Behaviour behaviour in _hidden) behaviour.enabled = true;
        foreach (GameObject hidden in _hiddenObjects) hidden.SetActive(true);
        return StepResult.Succeeded(_path);
    }
}
