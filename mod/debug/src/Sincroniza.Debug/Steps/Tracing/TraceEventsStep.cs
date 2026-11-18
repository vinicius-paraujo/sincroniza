using System;
using System.Globalization;
using System.IO;
using System.Linq;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes every event that reaches the state machines whose object name contains a given text, with the state
    /// the machine was in and whether its object was active, so an event that an arena sends and nobody acts on
    /// can be followed to the machine that dropped it.
    /// </summary>
    public sealed class TraceEventsStep : IStep
    {
        private static Hook _hook, _enter;
        private static string _file;
        private static string[] _names = new string[0];
        private readonly string _folder;
        private readonly string[] _requested;

        public TraceEventsStep(string folder, string names)
        {
            _folder = folder;
            _requested = (names ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public string Description => $"trace events of {string.Join(", ", _requested)}";

        public void Start()
        {
            Directory.CreateDirectory(_folder);
            _file = Path.Combine(_folder, "events.txt");
            _names = _requested;
            if (_hook == null)
            {
                _hook = new Hook(typeof(Fsm).GetMethod(nameof(Fsm.Event), new[] { typeof(FsmEvent) }),
                    (Action<Action<Fsm, FsmEvent>, Fsm, FsmEvent>)OnEvent);
                _enter = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                    (Action<Action<FsmState>, FsmState>)OnEnter);
            }
        }

        public StepResult Poll() => StepResult.Succeeded("tracing events to " + _file);

        // When an arena starts a wave, the group it sends the wave's events to is written with what it holds.
        private static void OnEnter(Action<FsmState> original, FsmState state)
        {
            try
            {
                if (state.Fsm.Name == "Battle Control" && state.Name.StartsWith("Wave"))
                {
                    var group = state.Fsm.Variables.FindFsmGameObject(state.Name)?.Value;
                    var held = group == null ? "no group" : string.Join(", ", group.GetComponentsInChildren<UnityEngine.Transform>(true)
                        .Where(child => child != group.transform && child.parent == group.transform)
                        .Select(child => $"{child.name} ({(child.gameObject.activeSelf ? "on" : "off")}, {child.GetComponents<PlayMakerFSM>().Length} fsm)"));
                    File.AppendAllText(_file, $"{DateTime.Now:HH:mm:ss.fff}\tenter {state.Name}\tgroup {(group == null ? "-" : group.name)} holds: {held}{Environment.NewLine}");
                }
                else if (_names.Any(name => (state.Fsm.GameObjectName ?? "").Contains(name.Trim())))
                {
                    // Each state a traced object enters, with its object variables, to follow a projectile's life.
                    var owner = state.Fsm.GameObject;
                    var refs = string.Join(",", state.Fsm.Variables.GameObjectVariables.Select(v => v.Name + "=" + (v.Value == null ? "none" : v.Value.name)));
                    if (Described.Add(state.Fsm.Name + "/" + state.Name))
                    {
                        // The first time a state is seen, its actions and their values, since a projectile's machine
                        // lives in a template that the extracted rooms do not contain.
                        var actions = string.Join(" | ", state.Actions.Select(action => action.GetType().Name + "(" + string.Join(", ",
                            action.GetType().GetFields().Select(field => field.Name + "=" + Describe(field.GetValue(action)))) + ")"));
                        File.AppendAllText(_file, $"describe\t{state.Fsm.Name}\t{state.Name}\t{actions}{Environment.NewLine}");
                    }
                    File.AppendAllText(_file, $"{DateTime.Now:HH:mm:ss.fff}\tstate\t{state.Fsm.GameObjectName}#{(owner == null ? 0 : owner.GetInstanceID())}\t{state.Fsm.Name}\t{state.Name}\t{refs}\thost {StartReport.SceneHost}{Environment.NewLine}");
                }
            }
            catch (Exception)
            {
                // Tracing must never stop the state itself.
            }

            original(state);
        }

        private static readonly System.Collections.Generic.HashSet<string> Described = new System.Collections.Generic.HashSet<string>();

        private static string Describe(object value)
        {
            switch (value)
            {
                case null: return "null";
                case NamedVariable variable: return (variable.UsesVariable ? "var:" + variable.Name + "=" : "") + variable.ToString();
                case FsmEvent fsmEvent: return "event:" + fsmEvent.Name;
                case FsmOwnerDefault owner: return owner.OwnerOption.ToString();
                default: return value.ToString();
            }
        }

        private static void OnEvent(Action<Fsm, FsmEvent> original, Fsm fsm, FsmEvent fsmEvent)
        {
            var before = fsm.ActiveStateName;
            original(fsm, fsmEvent);
            try
            {
                var name = fsm.GameObjectName ?? "";
                foreach (var wanted in _names)
                {
                    if (!name.Contains(wanted.Trim())) continue;
                    File.AppendAllText(_file, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff}\t{1}\t{2}\t{3}\t{4} -> {5}\tactive {6}\thost {7}{8}",
                        DateTime.Now, name, fsm.Name, fsmEvent == null ? "null" : fsmEvent.Name, before, fsm.ActiveStateName,
                        fsm.GameObject != null && fsm.GameObject.activeInHierarchy, StartReport.SceneHost, Environment.NewLine));
                    break;
                }
            }
            catch (Exception)
            {
                // Tracing must never stop the event itself.
            }
        }
    }
}
