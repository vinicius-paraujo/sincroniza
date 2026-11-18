using System;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps
{
    public sealed class VisualLayoutStep : IStep
    {
        public string Description => "check rendered menu bounds and single-line list labels";
        public void Start() { }
        public StepResult Poll()
        {
            var screen = UIManager.instance.currentDynamicMenu;
            if (screen == null || screen.name != "SincronizaVisualsScreen") return StepResult.Waiting("waiting for looks screen");
            var regions = screen.content.GetComponentsInChildren<MenuButton>(true).Select(b => (RectTransform)b.transform)
                .Concat(screen.controls.GetComponentsInChildren<MenuButton>(true).Select(b => (RectTransform)b.transform))
                .Concat(new[] { screen.content.transform.Find("Preview"), screen.content.transform.Find("Name"), screen.content.transform.Find("Description") }.Cast<RectTransform>()).ToArray();
            var bounds = regions.Select(r => BoundsIn(screen.transform, r)).ToArray();
            for (var i = 0; i < bounds.Length; i++)
            {
                var box = bounds[i];
                if (box.min.x < -961 || box.max.x > 961 || box.min.y < -541 || box.max.y > 541)
                    return StepResult.Failed($"{regions[i].name} extends outside the reference frame: {box}");
                for (var j = i + 1; j < bounds.Length; j++)
                {
                    if (box.min.x < bounds[j].max.x && box.max.x > bounds[j].min.x && box.min.y < bounds[j].max.y && box.max.y > bounds[j].min.y)
                        return StepResult.Failed($"{regions[i].name} overlaps {regions[j].name}");
                }
            }
            foreach (var text in screen.content.GetComponentsInChildren<Text>())
            {
                if (text.cachedTextGenerator.lineCount > (text.name == "Description" ? 2 : 1))
                    return StepResult.Failed($"{text.text} wraps beyond its reserved text area");
                if (text.cachedTextGenerator.characterCountVisible == 0 && !string.IsNullOrEmpty(text.text))
                    return StepResult.Failed($"{text.name} did not render its text");
            }
            return StepResult.Succeeded($"{bounds.Length} regions fit without overlap; text fits its allotted lines");
        }

        private static Bounds BoundsIn(Transform root, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var bounds = new Bounds(root.InverseTransformPoint(corners[0]), Vector3.zero);
            for (var i = 1; i < corners.Length; i++) bounds.Encapsulate(root.InverseTransformPoint(corners[i]));
            return bounds;
        }
    }
}
