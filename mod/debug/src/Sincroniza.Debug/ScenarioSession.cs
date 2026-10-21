using System;
using System.IO;
using Newtonsoft.Json;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug {
    /// <summary>
    /// Loads a scenario file, runs it every frame and writes the report next to the file before quitting.
    /// </summary>
    public sealed class ScenarioSession : MonoBehaviour {
        /// <summary>Set by a step that hands the game over to a person instead of closing it.</summary>
        public static bool KeepOpen { get; set; }

        private ScenarioRunner _runner;
        private string _reportPath;
        private string _name;
        private int _stepCount;

        public static void Start(string scenarioPath, Action<string> log) {
            // Scenarios run unattended, often with the window in the background.
            Application.runInBackground = true;

            var host = new GameObject("Sincroniza Debug Scenario");
            DontDestroyOnLoad(host);
            var session = host.AddComponent<ScenarioSession>();
            session.Load(scenarioPath, log);
        }

        private void Load(string scenarioPath, Action<string> log) {
            _reportPath = Path.ChangeExtension(scenarioPath, ".report.txt");
            _name = Path.GetFileNameWithoutExtension(scenarioPath);
            try {
                var spec = JsonConvert.DeserializeObject<ScenarioSpec>(File.ReadAllText(scenarioPath));
                var output = Path.Combine(Path.GetDirectoryName(scenarioPath), _name + ".output");
                var steps = GameSteps.Catalog(Clock, output).Build(spec);
                _stepCount = steps.Count;
                _runner = new ScenarioRunner(steps, Clock);
                log($"Running scenario {_name} with {_stepCount} steps.");
            } catch (Exception e) when (e is IOException || e is JsonException || e is ScenarioException) {
                File.WriteAllText(_reportPath, $"Scenario: {_name}{Environment.NewLine}Result: INVALID{Environment.NewLine}{e.Message}");
                Application.Quit();
            }
        }

        private static double Clock() => Time.realtimeSinceStartup;

        private void Update() {
            if (_runner == null) {
                return;
            }

            _runner.Tick();
            if (!_runner.IsFinished) {
                return;
            }

            File.WriteAllLines(_reportPath, ReportFormatter.Format(_name, _runner, _stepCount));
            _runner = null;
            if (!KeepOpen) {
                Application.Quit();
            }
        }
    }
}
