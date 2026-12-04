using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes every state change of the named objects' machines for the rest of the run, as this copy runs them, so
/// the states an enemy went through between two checks can be read against the mod log.
/// </summary>
public sealed class TraceFsmStatesStep : IStep
{
    private readonly string _file;
    private readonly IReadOnlyCollection<string> _objects;

    public TraceFsmStatesStep(string folder, IReadOnlyCollection<string> objects)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "fsm-states.txt");
        _objects = objects;
    }

    public string Description => "trace the states of " + string.Join(", ", _objects);
    public void Start() => new GameObject("FSM state tracer").AddComponent<Tracer>().Begin(_file, _objects);
    public StepResult Poll() => StepResult.Succeeded("tracing to " + _file);

    private sealed class Tracer : MonoBehaviour
    {
        private readonly Dictionary<PlayMakerFSM, string> _last = new();
        private string _file;
        private IReadOnlyCollection<string> _objects;

        public void Begin(string file, IReadOnlyCollection<string> objects)
        {
            _file = file;
            _objects = objects;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            foreach (PlayMakerFSM fsm in FindObjectsOfType<PlayMakerFSM>().Where(machine => _objects.Contains(machine.gameObject.name)))
            {
                string state = fsm.ActiveStateName;
                if (_last.TryGetValue(fsm, out string last) && last == state) continue;
                _last[fsm] = state;
                Write($"{Game.Scene} {fsm.gameObject.name} / {fsm.FsmName}: {last ?? "-"} -> {state}");
            }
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
