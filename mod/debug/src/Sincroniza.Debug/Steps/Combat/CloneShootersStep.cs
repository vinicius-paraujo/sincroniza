using System;
using System.Collections.Generic;
using System.Linq;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Fills a room with copies of one of its own shooting enemies, made as soon as the room loads and before HKMP
    /// looks for its entities, so every player registers the same copies in the same order as if the room had
    /// them. Once a fight is under way the scene host wakes the copies, as their summon would.
    /// </summary>
    public sealed class CloneShootersStep : IStep
    {
        private static bool _installed;
        private static string _scene, _template, _wake;
        private static int _count;
        private static Vector2 _from, _to;
        private static readonly List<PlayMakerFSM> Woken = new List<PlayMakerFSM>();
        private static readonly List<GameObject> Clones = new List<GameObject>();

        public CloneShootersStep(string scene, string template, int count, Vector2 from, Vector2 to, string wake)
        {
            _scene = scene; _template = template; _count = count; _from = from; _to = to; _wake = wake;
        }

        public string Description => $"clone {_count} {_template} into {_scene}";

        public void Start()
        {
            if (_installed) return;
            _installed = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            ModHooks.HeroUpdateHook += Wake;
        }

        public StepResult Poll() => StepResult.Succeeded("armed for the next load of " + _scene);

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != _scene) return;
            Clones.Clear();
            Woken.Clear();
            // The first copy in the room's own order, the same on every player.
            var template = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject).FirstOrDefault(body => body.name == _template);
            if (template == null) return;
            for (var i = 0; i < _count; i++)
            {
                var at = Vector2.Lerp(_from, _to, _count == 1 ? 0.5f : i / (float)(_count - 1));
                var clone = UnityEngine.Object.Instantiate(template, new Vector3(at.x, at.y, template.transform.position.z),
                    template.transform.rotation);
                clone.name = $"{_template} (stress {i})";
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(clone, scene);
                clone.SetActive(true);
                Clones.Add(clone);
            }
        }

        private static void Wake()
        {
            try
            {
                if (Clones.Count == 0 || !StartReport.RunsRoom || Game.Scene != _scene) return;
                var arena = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == "Battle Control");
                if (arena == null || !arena.ActiveStateName.StartsWith("Wave")) return;
                foreach (var clone in Clones.Where(clone => clone != null && clone.activeInHierarchy))
                {
                    foreach (var fsm in clone.GetComponents<PlayMakerFSM>())
                    {
                        if (Woken.Contains(fsm)) continue;
                        Woken.Add(fsm);
                        fsm.SendEvent(_wake);
                    }
                }
            }
            catch (Exception)
            {
                // A copy that cannot be woken stays asleep; the test goes on.
            }
        }
    }
}
