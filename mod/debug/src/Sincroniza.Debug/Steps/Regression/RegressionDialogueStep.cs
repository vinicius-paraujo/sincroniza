using System.IO;
using System.Linq;
using System.Reflection;
using InControl;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Reads, in the background until the case ends, every dialogue the game shows, as a player does: while a dialogue
/// box shows text, the jump button is tapped and the game's own box turns its pages. Encounters talk before a fight,
/// and some bosses, such as Hornet, talk again after it and only leave the room once the text is read.
/// </summary>
public sealed class RegressionDialogueStep : IStep
{
    private static readonly FieldInfo s_hidden = typeof(DialogueBox).GetField("hidden", BindingFlags.NonPublic | BindingFlags.Instance);
    private readonly string _folder;

    public RegressionDialogueStep(string folder) { _folder = folder; }

    public string Description => "read every dialogue the game shows, in the background";

    public static void StopAll()
    {
        foreach (Reader old in Object.FindObjectsOfType<Reader>()) Object.Destroy(old.gameObject);
    }

    public void Start()
    {
        StopAll();
        Reader reader = new GameObject("Sincroniza dialogue reader").AddComponent<Reader>();
        reader.File = Path.Combine(_folder, "dialogue.txt");
        Object.DontDestroyOnLoad(reader.gameObject);
    }

    public StepResult Poll() => StepResult.Succeeded();

    private static bool Showing() => Object.FindObjectsOfType<DialogueBox>()
        .Any(box => box.gameObject.activeInHierarchy && !(bool)s_hidden.GetValue(box) && !string.IsNullOrEmpty(box.currentConversation));

    private sealed class Reader : MonoBehaviour
    {
        private const float PressSeconds = 0.1f;
        private const float ReleaseSeconds = 0.4f;
        private static readonly ScenarioBinding s_binding = new();
        public string File;
        private bool _pressed;
        private float _changedAt;
        private string _conversation;

        private void Update()
        {
            if (InputHandler.Instance == null) return;
            if (!Showing()) { Release(); return; }
            string conversation = Object.FindObjectsOfType<DialogueBox>().Select(box => box.currentConversation).FirstOrDefault(name => !string.IsNullOrEmpty(name));
            if (conversation != _conversation)
            {
                _conversation = conversation;
                System.IO.File.AppendAllText(File, $"{System.DateTime.Now:HH:mm:ss.fff}\t{conversation}{System.Environment.NewLine}");
            }
            float held = Time.unscaledTime - _changedAt;
            if (_pressed && held >= PressSeconds) Release();
            else if (!_pressed && held >= ReleaseSeconds)
            {
                PlayerAction jump = InputHandler.Instance.inputActions.jump;
                if (!jump.HasBinding(s_binding)) jump.AddBinding(s_binding);
                _pressed = true;
                _changedAt = Time.unscaledTime;
            }
        }

        private void Release()
        {
            InputHandler.Instance?.inputActions?.jump.RemoveBinding(s_binding);
            if (_pressed) _changedAt = Time.unscaledTime;
            _pressed = false;
        }

        private void OnDestroy() => Release();
    }
}
