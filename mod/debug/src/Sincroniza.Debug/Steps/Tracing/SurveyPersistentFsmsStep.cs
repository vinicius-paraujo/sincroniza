using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using HutongGames.PlayMaker;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using Scenes = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes the state machine behind every saved on/off room object of a range of scenes: the machine that keeps the
/// object's "Activated" value, its first state and, for each state, its actions and where each event leads. Each scene
/// is loaded beside the current one, read and unloaded, so the survey covers rooms the hero never visits. It shows
/// which machines read "Activated" only when the room starts, and so ignore a change made while a player is inside.
/// </summary>
public sealed class SurveyPersistentFsmsStep : IStep
{
    private readonly string _file;
    private readonly int _first;
    private readonly int _last;
    private Surveyor _surveyor;

    public SurveyPersistentFsmsStep(string folder, int first, int last)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, $"persistent-fsms-{first}-{last}.txt");
        _first = first;
        _last = last;
    }

    public string Description => $"survey the saved room objects of scenes {_first} to {_last}";

    public void Start()
    {
        File.WriteAllText(_file, "");
        _surveyor = new GameObject("Sincroniza persistent FSM survey").AddComponent<Surveyor>();
        UnityEngine.Object.DontDestroyOnLoad(_surveyor.gameObject);
        _surveyor.Run(_file, _first, Math.Min(_last, Scenes.sceneCountInBuildSettings - 1));
    }

    public StepResult Poll()
    {
        if (!_surveyor.Done) return StepResult.Waiting($"scene {_surveyor.Current}");
        UnityEngine.Object.Destroy(_surveyor.gameObject);
        return StepResult.Succeeded($"{_surveyor.Objects} object(s) written to {_file}");
    }

    private sealed class Surveyor : MonoBehaviour
    {
        public bool Done;
        public int Current;
        public int Objects;

        public void Run(string file, int first, int last) => StartCoroutine(Survey(file, first, last));

        private IEnumerator Survey(string file, int first, int last)
        {
            for (Current = first; Current <= last; Current++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(Current);
                string name = Path.GetFileNameWithoutExtension(path);
                if (Scenes.GetSceneByBuildIndex(Current).isLoaded || name.StartsWith("Menu") || name == "Pre_Menu_Intro")
                {
                    continue;
                }

                AsyncOperation load;
                try { load = Scenes.LoadSceneAsync(Current, LoadSceneMode.Additive); }
                catch (Exception e) { File.AppendAllText(file, $"SCENE\t{name}\tload failed: {e.Message}\n"); continue; }
                if (load == null) continue;
                while (!load.isDone) yield return null;

                Scene scene = Scenes.GetSceneByBuildIndex(Current);
                var text = new StringBuilder();
                try
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        foreach (PersistentBoolItem item in root.GetComponentsInChildren<PersistentBoolItem>(true))
                        {
                            Objects++;
                            Describe(text, name, item);
                        }
                    }
                }
                catch (Exception e)
                {
                    text.Append($"SCENE\t{name}\tread failed: {e.Message}\n");
                }

                File.AppendAllText(file, text.ToString());
                AsyncOperation unload = Scenes.UnloadSceneAsync(scene);
                while (unload != null && !unload.isDone) yield return null;
            }

            Done = true;
        }

        private static void Describe(StringBuilder text, string scene, PersistentBoolItem item)
        {
            var kinds = new StringBuilder();
            foreach (MonoBehaviour component in item.GetComponents<MonoBehaviour>())
            {
                if (component != null) kinds.Append(component.GetType().Name).Append(',');
            }

            text.Append($"OBJECT\t{scene}\t{item.gameObject.name}\t{kinds}\n");
            foreach (PlayMakerFSM fsm in item.GetComponents<PlayMakerFSM>())
            {
                if (fsm.FsmVariables.FindFsmBool("Activated") == null) continue;
                text.Append($"FSM\t{fsm.FsmName}\tstart {fsm.Fsm.StartState}\n");
                foreach (FsmState state in fsm.FsmStates)
                {
                    text.Append($"STATE\t{state.Name}\n");
                    foreach (FsmStateAction action in state.Actions)
                    {
                        text.Append($"ACTION\t{action.GetType().Name}{Fields(action)}\n");
                    }

                    foreach (FsmTransition transition in state.Transitions)
                    {
                        text.Append($"GO\t{transition.EventName} -> {transition.ToState}\n");
                    }
                }
            }
        }

        // The bools, events and strings an action works with, which tell what it tests, sends or switches.
        private static string Fields(FsmStateAction action)
        {
            var fields = new StringBuilder();
            foreach (FieldInfo field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object value = field.GetValue(action);
                string shown = value switch
                {
                    FsmBool b => b.UsesVariable ? "@" + b.Name : b.Value.ToString(),
                    FsmEvent e => e?.Name,
                    FsmString s => s.UsesVariable ? "@" + s.Name : s.Value,
                    FsmOwnerDefault o => o.OwnerOption == OwnerDefaultOption.UseOwner ? "owner" : o.GameObject?.Value?.name,
                    FsmGameObject g => g.Value != null ? g.Value.name : null,
                    _ => null,
                };
                if (!string.IsNullOrEmpty(shown)) fields.Append($" {field.Name}={shown}");
            }

            return fields.ToString();
        }
    }
}
