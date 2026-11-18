using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes, from now on and without holding the steps that follow, every frame in which an enemy of the room is
    /// switched on or off, with the state its arena is in, so an enemy an arena wakes and something else puts back
    /// to sleep shows when that happens.
    /// </summary>
    public sealed class TraceActiveStep : IStep
    {
        private static bool _installed;
        private static string _file;
        private static readonly Dictionary<GameObject, bool> Last = new Dictionary<GameObject, bool>();
        private readonly string _folder;

        public TraceActiveStep(string folder) { _folder = folder; }
        public string Description => "trace enemies being switched on and off";

        public void Start()
        {
            Directory.CreateDirectory(_folder);
            _file = Path.Combine(_folder, "active.txt");
            if (_installed) return;
            _installed = true;
            ModHooks.HeroUpdateHook += Update;
        }

        public StepResult Poll() => StepResult.Succeeded("tracing to " + _file);

        private static void Update()
        {
            try
            {
                var arena = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>()
                    .FirstOrDefault(fsm => fsm.FsmName == "Battle Control")?.ActiveStateName ?? "-";
                // Every enemy of the room, also those HKMP does not track, such as one carried by a summon.
                foreach (var body in UnityEngine.Object.FindObjectsOfType<HealthManager>(true).Select(health => health.gameObject)
                             .Where(body => body.scene.name == Game.Scene))
                {
                    var now = body.activeSelf;
                    if (Last.TryGetValue(body, out var before) && before == now) continue;
                    Last[body] = now;
                    File.AppendAllText(_file, $"{DateTime.Now:HH:mm:ss.fff}\t{body.name}\t{(now ? "on" : "off")}\tshown {body.activeInHierarchy}\tparent {(body.transform.parent == null ? "-" : body.transform.parent.name)}\tarena {arena}\thost {StartReport.SceneHost}{Environment.NewLine}");
                }
            }
            catch (Exception)
            {
                // Tracing must never disturb the game.
            }
        }
    }
}
