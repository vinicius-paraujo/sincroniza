using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes, in the background, every object of the current room whose name contains a given text and that this copy
/// draws, so the enemies each player sees can be counted and compared between copies. A line is written whenever the
/// drawn set changes, and at least every two seconds.
/// </summary>
/// <remarks>
/// An object counts as drawn when it is active in the hierarchy and its renderer is on. A name ending in "(Clone)"
/// marks a copy made at runtime, such as the replica that follows another player's original.
/// </remarks>
public sealed class CountObjectsStep : IStep
{
    private readonly string _folder;
    private readonly string _name;

    public CountObjectsStep(string folder, string name)
    {
        _folder = folder;
        _name = name;
    }

    public string Description => $"count the drawn objects named {_name} in the background";

    public void Start()
    {
        foreach (Counter old in UnityEngine.Object.FindObjectsOfType<Counter>()) UnityEngine.Object.Destroy(old.gameObject);
        Directory.CreateDirectory(_folder);
        Counter counter = new GameObject("Sincroniza object counter").AddComponent<Counter>();
        counter.File = Path.Combine(_folder, "counts.txt");
        counter.Name = _name;
        UnityEngine.Object.DontDestroyOnLoad(counter.gameObject);
    }

    public StepResult Poll() => StepResult.Succeeded("counting to " + Path.Combine(_folder, "counts.txt"));

    private sealed class Counter : MonoBehaviour
    {
        public string File;
        public string Name;
        private string _last = "";
        private float _nextForced;
        private float _nextSample;

        private void Update()
        {
            if (Time.unscaledTime < _nextSample) return;
            _nextSample = Time.unscaledTime + 0.1f;
            try
            {
                var drawn = UnityEngine.Object.FindObjectsOfType<Transform>()
                    .Select(t => t.gameObject)
                    .Where(go => go.name.Contains(Name) && go.activeInHierarchy && IsDrawn(go))
                    .OrderBy(go => go.name, StringComparer.Ordinal)
                    .ThenBy(go => go.GetInstanceID())
                    .Select(Describe)
                    .ToList();
                string summary = string.Join(" ; ", drawn.Select(d => d.Split('@')[0]).ToArray());
                if (summary == _last && Time.unscaledTime < _nextForced) return;
                _last = summary;
                _nextForced = Time.unscaledTime + 2f;
                System.IO.File.AppendAllText(File, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff}\t{1}\thost {2}\tdrawn {3}\t{4}{5}",
                    DateTime.Now, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, StartReport.SceneHost,
                    drawn.Count, string.Join(" | ", drawn.ToArray()), Environment.NewLine));
            }
            catch (Exception)
            {
                // Counting must never disturb the game.
            }
        }

        private static bool IsDrawn(GameObject go)
        {
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            return renderer != null && renderer.enabled;
        }

        private static string Describe(GameObject go)
        {
            HealthManager health = go.GetComponent<HealthManager>();
            string life = health == null ? "no-hp" : health.GetIsDead() ? "dead" : "hp" + health.hp;
            string parent = go.transform.parent == null ? "root" : go.transform.parent.name;
            Vector3 p = go.transform.position;
            return string.Format(CultureInfo.InvariantCulture, "{0}#{1} {2} in {3}@({4:0.0},{5:0.0})",
                go.name, go.GetInstanceID(), life, parent, p.x, p.y);
        }
    }
}
