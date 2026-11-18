using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps
{
    public sealed class PauseCursorStep : IStep
    {
        private float _started;
        public string Description => "only the selected pause entry has visible native cursors";
        public void Start() => _started = Time.unscaledTime;
        public StepResult Poll()
        {
            // Native reveal/hide clips briefly overlap while focus moves.
            if (Time.unscaledTime - _started < 0.6f) return StepResult.Waiting("waiting for native cursor transitions");
            var pause = UIManager.instance?.pauseMenuScreen;
            var selected = EventSystem.current?.currentSelectedGameObject;
            var buttons = pause?.controls?.GetComponentsInChildren<MenuSelectable>(true);
            if (buttons == null || selected == null) return StepResult.Failed("pause selection is missing");
            var visible = buttons.Select(button => new
            {
                button.name,
                Left = Visible(button.leftCursor),
                Right = Visible(button.rightCursor),
            }).ToArray();
            var correct = visible.Length == 4 && visible.All(row => row.Left == (row.name == selected.name)
                && row.Right == (row.name == selected.name));
            var detail = $"selected {selected.name}; " + string.Join("; ", visible.Select(row => $"{row.name}: {row.Left}/{row.Right}"));
            return correct ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
        }
        private static bool Visible(Animator cursor)
        {
            var image = cursor?.GetComponent<Image>();
            // The native hidden clip uses an opaque but empty sprite.
            return cursor != null && cursor.gameObject.activeInHierarchy && image != null && image.enabled
                && image.color.a > 0.05f && image.sprite != null && image.sprite.name != "blank_frame";
        }
    }
}
