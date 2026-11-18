using Sincroniza.Client.Diagnostics;
using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug
{
    /// <summary>
    /// The diagnostic shortcuts, which exist only while the development mod is installed. Collection starts on its
    /// own; F6 pauses or resumes it and F8 marks a problem. A soft orange rim shows for a moment whenever a
    /// capture is taken, by F8 or on its own, so a capture is never silent.
    /// </summary>
    public sealed class FlightMarkKey : MonoBehaviour
    {
        private static readonly Color Orange = new Color(1f, 0.58f, 0.18f, 0.9f);

        private bool _started;
        private GameObject _border;

        public static void Install()
        {
            var obj = new GameObject("Sincroniza Debug Flight Mark");
            DontDestroyOnLoad(obj);
            obj.AddComponent<FlightMarkKey>()._border = Border(obj.transform);
        }

        private void Update()
        {
            var recorder = FlightRecorder.Current;
            if (recorder == null)
            {
                _border.SetActive(false);
                return;
            }

            // The recorder is created with the client addon, after this component.
            if (!_started)
            {
                _started = true;
                recorder.Collecting = true;
            }

            if (Input.GetKeyDown(KeyCode.F6)) recorder.Collecting = !recorder.Collecting;
            if (Input.GetKeyDown(KeyCode.F8) && recorder.Collecting)
            {
                recorder.MarkProblem();
                Flash();
            }
            // Captures saved on their own, such as after an exception, show as well.
            if (recorder.LastCapture != _seen)
            {
                _seen = recorder.LastCapture;
                Flash();
            }
            _border.SetActive(Time.unscaledTime < _shownUntil);
        }

        // Collecting goes on the whole session, so a rim kept for it says nothing; it shows the moment a capture
        // is taken instead, long enough to be noticed.
        private const float Shown = 2f;
        private float _shownUntil;
        private string _seen;

        private void Flash() => _shownUntil = Time.unscaledTime + Shown;

        // The same soft rim as the spectator's dream vignette, in orange, so it reads as part of the mod's look.
        private static GameObject Border(Transform parent)
        {
            var canvasObject = new GameObject("Border");
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            var rim = new GameObject("Rim", typeof(RectTransform)).GetComponent<RectTransform>();
            rim.SetParent(canvasObject.transform, false);
            rim.anchorMin = Vector2.zero;
            rim.anchorMax = Vector2.one;
            rim.sizeDelta = Vector2.zero;
            var image = rim.gameObject.AddComponent<Image>();
            image.sprite = DrawnSprites.DreamRim;
            image.color = Orange;
            image.raycastTarget = false;
            return canvasObject;
        }
    }
}
