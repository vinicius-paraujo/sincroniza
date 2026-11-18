using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Presses Enter on the reconnection screen the way a player does, through a key sent to the game window
    /// instead of calling the button. Fails when the button is not selected, since the key could not press it then.
    /// The report also says whether the cursor is shown and what a click at the button would hit; the click itself
    /// is checked by hand, because Unity reads mouse buttons as raw input and ignores posted clicks.
    /// </summary>
    public sealed class ReconnectionKeyStep : IStep
    {
        private const uint KeyDown = 0x0100, KeyUp = 0x0101;
        private const int Return = 0x0D;

        public string Description => "press Enter on the reconnection screen";

        public void Start() { }

        public StepResult Poll()
        {
            var screen = GameObject.Find("Sincroniza Reconnection");
            var button = screen != null ? screen.GetComponentInChildren<Button>() : null;
            var group = screen != null ? screen.GetComponent<CanvasGroup>() : null;
            if (button == null || group == null || group.alpha < 0.9f) return StepResult.Waiting("reconnection screen not shown");

            var selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject;
            var state = $"cursor visible {Cursor.visible}, button selected {selected}, {EventSystemState(button)}";
            var window = Process.GetCurrentProcess().MainWindowHandle;
            {
                if (!selected) return StepResult.Failed(state);
                PostMessage(window, KeyDown, (IntPtr)Return, (IntPtr)1);
                PostMessage(window, KeyUp, (IntPtr)Return, unchecked((IntPtr)(int)0xC0000001));
            }

            return StepResult.Succeeded(state);
        }

        // What Unity's event system would do with a pointer over the button: which module is active and what it hits.
        private static string EventSystemState(Button button)
        {
            var events = EventSystem.current;
            if (events == null) return "no event system";
            var rect = (RectTransform)button.transform;
            var data = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(data, hits);
            var module = events.currentInputModule;
            var top = hits.Count > 0 ? hits[0].gameObject.name : "nothing";
            var flags = module == null ? "" : string.Join(" ", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(
                System.Linq.Enumerable.Where(module.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic),
                    f => f.FieldType == typeof(bool)), f => $"{f.Name}={f.GetValue(module)}")));
            return $"event system {events.name} enabled {events.isActiveAndEnabled}, module {(module != null ? module.GetType().Name + " " + module.isActiveAndEnabled : "none")}, " +
                   $"pointer at {data.position} hits {top} ({hits.Count}), flags {flags}";
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    }
}
