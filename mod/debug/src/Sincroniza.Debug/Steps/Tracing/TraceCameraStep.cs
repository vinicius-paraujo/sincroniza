using System;
using System.Globalization;
using System.IO;
using System.Linq;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes every camera lock the knight enters or leaves and every lock the camera takes, releases or switches to,
/// with the locks it holds afterwards, so a lock that never takes hold can be followed to the step that dropped it.
/// </summary>
public sealed class TraceCameraStep : IStep
{
    private static Hook s_lock, s_release, s_mode, s_enter, s_exit;
    private static string s_file;
    private readonly string _folder;

    public TraceCameraStep(string folder) => _folder = folder;

    public string Description => "trace the camera locks";

    public void Start()
    {
        Directory.CreateDirectory(_folder);
        s_file = Path.Combine(_folder, "camera.txt");
        if (s_lock != null) return;
        s_lock = new Hook(typeof(CameraController).GetMethod(nameof(CameraController.LockToArea)),
            (Action<Action<CameraController, CameraLockArea>, CameraController, CameraLockArea>)((original, camera, area) =>
            {
                original(camera, area);
                Write(camera, "lock " + Name(area));
            }));
        s_release = new Hook(typeof(CameraController).GetMethod(nameof(CameraController.ReleaseLock)),
            (Action<Action<CameraController, CameraLockArea>, CameraController, CameraLockArea>)((original, camera, area) =>
            {
                original(camera, area);
                Write(camera, "release " + Name(area));
            }));
        s_mode = new Hook(typeof(CameraController).GetMethod(nameof(CameraController.SetMode)),
            (Action<Action<CameraController, CameraController.CameraMode>, CameraController, CameraController.CameraMode>)((original, camera, mode) =>
            {
                CameraController.CameraMode before = camera.mode;
                original(camera, mode);
                if (before != camera.mode) Write(camera, $"mode {before} -> {camera.mode}");
            }));
        s_enter = new Hook(typeof(CameraLockArea).GetMethod(nameof(CameraLockArea.OnTriggerEnter2D)),
            (Action<Action<CameraLockArea, Collider2D>, CameraLockArea, Collider2D>)((original, area, other) =>
            {
                original(area, other);
                if (other.CompareTag("Player")) Write(GameCameras.instance?.cameraController, "enter " + Name(area));
            }));
        s_exit = new Hook(typeof(CameraLockArea).GetMethod(nameof(CameraLockArea.OnTriggerExit2D)),
            (Action<Action<CameraLockArea, Collider2D>, CameraLockArea, Collider2D>)((original, area, other) =>
            {
                original(area, other);
                if (other.CompareTag("Player")) Write(GameCameras.instance?.cameraController, "exit " + Name(area));
            }));
    }

    public StepResult Poll() => StepResult.Succeeded("tracing the camera to " + s_file);

    private static string Name(CameraLockArea area) => area == null ? "none"
        : $"{area.name}#{area.GetInstanceID()} ({(area.gameObject.activeInHierarchy ? "on" : "off")}, priority {area.maxPriority}, {area.gameObject.scene.name})";

    private static readonly System.Reflection.FieldInfo s_current = typeof(CameraController).GetField("currentLockArea", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    private static CameraLockArea Current(CameraController camera) => (CameraLockArea)s_current.GetValue(camera);

    private static void Write(CameraController camera, string what)
    {
        try
        {
            if (s_file == null || camera == null) return;
            Vector3 hero = HeroController.instance == null ? Vector3.zero : HeroController.instance.transform.position;
            string held = string.Join(", ", camera.lockZoneList.Select(Name));
            File.AppendAllText(s_file, string.Format(CultureInfo.InvariantCulture,
                "{0:HH:mm:ss.fff}\t{1}\tmode {2}\tcurrent {3}\theld [{4}]\thero ({5:F1}, {6:F1})\tstate {7}\thost {8}{9}",
                DateTime.Now, what, camera.mode, Name(Current(camera)), held, hero.x, hero.y,
                GameManager.instance == null ? "-" : GameManager.instance.gameState.ToString(), StartReport.SceneHost, Environment.NewLine));
        }
        catch (Exception)
        {
            // Tracing must never stop the camera itself.
        }
    }
}
