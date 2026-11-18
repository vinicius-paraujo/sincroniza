using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes where a room's battle gates, fight triggers and doors stand, so the waiting area of each fight can
    /// be chosen from measurements instead of guesses. Inactive objects are included: a gate that is open, or a
    /// trigger already spent, is still where the fight takes place.
    /// </summary>
    public sealed class SurveyArenaStep : IStep
    {
        private const string GateFsm = "BG Control";

        private readonly string _folder;
        private readonly string[] _triggers;

        public SurveyArenaStep(string folder, string triggers)
        {
            _folder = folder;
            _triggers = (triggers ?? "").Split(',').Select(name => name.Trim()).Where(name => name.Length > 0).ToArray();
        }

        public string Description => $"survey the gates, triggers and doors of {Game.Scene}";
        public void Start() { }

        public StepResult Poll()
        {
            var hero = HeroController.instance;
            if (hero == null) return StepResult.Waiting("waiting for the knight");
            var scene = Game.Scene;
            var objects = Resources.FindObjectsOfTypeAll<GameObject>().Where(o => o.scene.name == scene || o.scene.name == scene + "_boss").ToList();

            var gates = objects.Select(o => o.GetComponents<PlayMakerFSM>().FirstOrDefault(m => m.FsmName == GateFsm))
                .Where(machine => machine != null)
                .Select(machine => new { name = machine.gameObject.name, active = machine.gameObject.activeInHierarchy, area = Area(machine.gameObject) })
                .Where(gate => gate.area != null)
                .Select(gate => new { gate.name, gate.active, x = gate.area.Value.center.x, y = gate.area.Value.center.y, bottom = gate.area.Value.yMin, top = gate.area.Value.yMax, width = gate.area.Value.width })
                .OrderBy(gate => gate.x).ToList();

            var triggers = objects.Where(o => _triggers.Contains(o.name)).SelectMany(o => o.GetComponents<BoxCollider2D>().Select(box =>
            {
                var area = Box(o, box);
                return new { name = o.name, active = o.activeInHierarchy, left = area.xMin, right = area.xMax, bottom = area.yMin, top = area.yMax };
            })).ToList();

            var doors = objects.Where(o => o.GetComponent<TransitionPoint>() != null)
                .Select(o => new { name = o.name, x = o.transform.position.x, y = o.transform.position.y }).OrderBy(door => door.name).ToList();

            Directory.CreateDirectory(_folder);
            var file = Path.Combine(_folder, $"survey-{scene}.json");
            var knight = (Vector2)hero.transform.position;
            File.WriteAllText(file, JsonConvert.SerializeObject(new { scene, knight = new { knight.x, knight.y }, gates, triggers, doors }, Formatting.Indented));
            return StepResult.Succeeded($"{gates.Count} gates, {triggers.Count} trigger areas, {doors.Count} doors in {file}");
        }

        // The collider's own bounds are empty while a gate is open, so the area is rebuilt from its size.
        private static Rect? Area(GameObject gate)
        {
            var box = gate.GetComponent<BoxCollider2D>();
            return box == null ? (Rect?)null : Box(gate, box);
        }

        private static Rect Box(GameObject owner, BoxCollider2D box)
        {
            // Through the transform's corners, so a gate turned on its side reads as lying across.
            var half = box.size / 2f;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f) })
            {
                var point = (Vector2)owner.transform.TransformPoint(box.offset + Vector2.Scale(half, corner));
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            UnityEngine.Debug.Log($"[Sincroniza Debug] survey {owner.name}: rotation {owner.transform.eulerAngles.z:0}, scale {owner.transform.lossyScale}");
            Modding.Logger.Log($"[Sincroniza Debug] survey {owner.name}: rotation {owner.transform.eulerAngles.z:0}, scale {owner.transform.lossyScale}");
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
