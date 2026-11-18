using System;
using System.Collections.Generic;
using System.Linq;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Fills a room with copies of one of its own shooting enemies, made as soon as the room loads and before HKMP
/// looks for its entities, so every player registers the same copies in the same order as if the room had
/// them. Once a fight is under way the scene host wakes the copies, as their summon would.
/// </summary>
public sealed class CloneShootersStep : IStep
{
    private static bool s_installed;
    private static string s_scene, s_template, s_wake;
    private static int s_count;
    private static Vector2 s_from, s_to;
    private static readonly List<PlayMakerFSM> Woken = new List<PlayMakerFSM>();
    private static readonly List<GameObject> Clones = new List<GameObject>();

    public CloneShootersStep(string scene, string template, int count, Vector2 from, Vector2 to, string wake)
    {
        s_scene = scene; s_template = template; s_count = count; s_from = from; s_to = to; s_wake = wake;
    }

    public string Description => $"clone {s_count} {s_template} into {s_scene}";

    public void Start()
    {
        if (s_installed) return;
        s_installed = true;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        ModHooks.HeroUpdateHook += Wake;
    }

    public StepResult Poll() => StepResult.Succeeded("armed for the next load of " + s_scene);

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != s_scene) return;
        Clones.Clear();
        Woken.Clear();
        // The first copy in the room's own order, the same on every player.
        GameObject template = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Select(transform => transform.gameObject).FirstOrDefault(body => body.name == s_template);
        if (template == null) return;
        for (int i = 0; i < s_count; i++)
        {
            var at = Vector2.Lerp(s_from, s_to, s_count == 1 ? 0.5f : i / (float)(s_count - 1));
            GameObject clone = UnityEngine.Object.Instantiate(template, new Vector3(at.x, at.y, template.transform.position.z),
                template.transform.rotation);
            clone.name = $"{s_template} (stress {i})";
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(clone, scene);
            clone.SetActive(true);
            Clones.Add(clone);
        }
    }

    private static void Wake()
    {
        try
        {
            if (Clones.Count == 0 || !StartReport.RunsRoom || Game.Scene != s_scene) return;
            PlayMakerFSM arena = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == "Battle Control");
            if (arena == null || !arena.ActiveStateName.StartsWith("Wave")) return;
            foreach (GameObject clone in Clones.Where(clone => clone != null && clone.activeInHierarchy))
            {
                foreach (PlayMakerFSM fsm in clone.GetComponents<PlayMakerFSM>())
                {
                    if (Woken.Contains(fsm)) continue;
                    Woken.Add(fsm);
                    fsm.SendEvent(s_wake);
                }
            }
        }
        catch (Exception)
        {
            // A copy that cannot be woken stays asleep; the test goes on.
        }
    }
}
