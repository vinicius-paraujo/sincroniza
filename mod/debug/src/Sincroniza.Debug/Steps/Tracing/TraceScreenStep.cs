using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes, for the rest of the run, what stands between the camera and the room: the knight and camera positions,
/// the camera fade, the screen blankers, and every visible renderer that covers the whole view. A line is written
/// only when one of them changes, so a screen that goes dark can be traced to the object that darkened it.
/// </summary>
public sealed class TraceScreenStep : IStep
{
    private readonly string _file;

    public TraceScreenStep(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "screen.txt");
    }

    public string Description => "trace what covers the screen";
    public void Start() => new GameObject("Screen tracer").AddComponent<Tracer>().Begin(_file);
    public StepResult Poll() => StepResult.Succeeded("tracing to " + _file);

    private sealed class Tracer : MonoBehaviour
    {
        private const float Interval = 0.25f;
        // Faders and blankers are named after what they do; their machine says whether they are showing.
        private static readonly string[] CoverNames = { "Fader", "Blanker", "Solid", "Black", "Dark", "Fade", "Flash" };
        private string _file;
        private string _lastCovers, _lastMachines, _lastPlace;
        private float _next;

        public void Begin(string file)
        {
            _file = file;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;
            Camera camera = GameCameras.instance?.mainCamera ?? Camera.main;
            if (camera == null) return;

            Vector3 hero = HeroController.instance != null ? HeroController.instance.transform.position : Vector3.zero;
            Vector3 eye = camera.transform.position;
            // Positions are rounded so that standing still writes nothing.
            string place = string.Format(CultureInfo.InvariantCulture, "knight ({0:0},{1:0}) camera ({2:0},{3:0})", hero.x, hero.y, eye.x, eye.y);
            string machines = string.Join("; ", Machines());
            string covers = string.Join("; ", Covers(camera));
            if (place == _lastPlace && machines == _lastMachines && covers == _lastCovers) return;
            _lastPlace = place;
            _lastMachines = machines;
            _lastCovers = covers;
            Write($"{Game.Scene} {place} | machines: {machines} | covering: {(covers.Length == 0 ? "none" : covers)}");
        }

        private static IEnumerable<string> Machines() =>
            FindObjectsOfType<PlayMakerFSM>()
                .Where(fsm => fsm.FsmName == "CameraFade" || CoverNames.Any(name => fsm.gameObject.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0))
                .Select(fsm => $"{fsm.gameObject.name}/{fsm.FsmName}={fsm.ActiveStateName}")
                .OrderBy(text => text, StringComparer.Ordinal);

        // A renderer covers the view when its bounds reach past every edge of the screen at its own depth.
        private static IEnumerable<string> Covers(Camera camera)
        {
            foreach (Renderer renderer in FindObjectsOfType<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.GetType().Name == "ParticleSystemRenderer") continue;
                Bounds bounds = renderer.bounds;
                Vector3 low = camera.WorldToViewportPoint(new Vector3(bounds.min.x, bounds.min.y, bounds.center.z));
                Vector3 high = camera.WorldToViewportPoint(new Vector3(bounds.max.x, bounds.max.y, bounds.center.z));
                if (low.z <= 0 || low.x > 0 || low.y > 0 || high.x < 1 || high.y < 1) continue;
                float alpha = AlphaOf(renderer);
                if (alpha <= 0.05f) continue;
                yield return string.Format(CultureInfo.InvariantCulture, "{0} [{1} order {2}] alpha {3:0.00} colour {4}",
                    renderer.gameObject.name, renderer.sortingLayerName, renderer.sortingOrder, alpha, ColourOf(renderer));
            }
        }

        private static float AlphaOf(Renderer renderer) => renderer switch
        {
            SpriteRenderer sprite => sprite.color.a,
            _ => renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_Color") ? renderer.sharedMaterial.color.a : 1f,
        };

        private static string ColourOf(Renderer renderer)
        {
            Color colour = renderer is SpriteRenderer sprite ? sprite.color
                : renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_Color") ? renderer.sharedMaterial.color : Color.white;
            return string.Format(CultureInfo.InvariantCulture, "({0:0.00},{1:0.00},{2:0.00})", colour.r, colour.g, colour.b);
        }

        private void Write(string text)
        {
            try
            {
                File.AppendAllText(_file, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} {1}{2}", DateTime.Now, text, Environment.NewLine));
            }
            catch (Exception)
            {
                // Tracing must never stop the run.
            }
        }
    }
}
