using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Sincroniza.Debug {
    /// <summary>
    /// Turns the knight's abilities on or off from the arena editor. A choice is kept in a file and enforced every
    /// frame, so it holds across rooms, deaths and game restarts until it is set back to what the save has.
    /// </summary>
    public sealed class KnightAbilities {
        /// <summary>What the save says, forced on, or forced off.</summary>
        public enum Choice { Save, On, Off }

        private static readonly (string Field, string Name)[] Known = {
            ("hasDash", "Dash"), ("hasShadowDash", "Shade dash"), ("hasWalljump", "Wall jump"),
            ("hasDoubleJump", "Double jump"), ("hasSuperDash", "Crystal dash"), ("hasAcidArmour", "Acid armour"),
            ("hasDreamNail", "Dream nail"), ("hasLantern", "Lantern"),
        };

        private readonly string _file;
        private Saved _saved = new Saved();

        // The value the save had before a choice was forced, so going back to the save gives it back.
        private sealed class Saved {
            public Dictionary<string, Choice> Choices { get; set; } = new Dictionary<string, Choice>();
            public Dictionary<string, bool> Original { get; set; } = new Dictionary<string, bool>();
        }

        private Dictionary<string, Choice> _choices => _saved.Choices;

        public KnightAbilities(string folder) {
            _file = Path.Combine(folder, "abilities.json");
            Load();
        }

        private void Load() {
            if (!File.Exists(_file)) return;
            try {
                _saved = JsonConvert.DeserializeObject<Saved>(File.ReadAllText(_file)) ?? new Saved();
            }
            catch (Exception error) {
                Modding.Logger.LogError($"[Sincroniza Debug] Could not read {_file}: {error}");
            }
        }

        private void Save() {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(_file));
                File.WriteAllText(_file, JsonConvert.SerializeObject(_saved, Formatting.Indented, new Newtonsoft.Json.Converters.StringEnumConverter()));
            }
            catch (Exception error) {
                Modding.Logger.LogError($"[Sincroniza Debug] Could not save {_file}: {error}");
            }
        }

        private Choice Of(string field) => _choices.TryGetValue(field, out var choice) ? choice : Choice.Save;

        // The game and the shared save write these fields back on loads and room changes, so setting them once
        // would not hold.
        public void Enforce() {
            var data = PlayerData.instance;
            if (data == null) return;
            foreach (var (field, _) in Known) {
                var choice = Of(field);
                if (choice == Choice.Save) continue;
                var wanted = choice == Choice.On;
                if (data.GetBool(field) != wanted) data.SetBool(field, wanted);
            }
        }

        /// <summary>The abilities tab of the editor's panel: one row per ability, each choice on its own button.</summary>
        public void Draw(GUIStyle head, GUIStyle label, GUIStyle dim, GUIStyle button, GUIStyle chosen) {
            GUILayout.BeginVertical();
            GUILayout.Label("Abilities - kept in abilities.json and applied in every room", head);
            GUILayout.Space(2);
            foreach (var (field, name) in Known) {
                var choice = Of(field);
                var has = PlayerData.instance != null && PlayerData.instance.GetBool(field);
                GUILayout.BeginHorizontal();
                GUILayout.Label(name, label, GUILayout.Width(120));
                GUILayout.Label(has ? "has it" : "lacks it", dim, GUILayout.Width(70));
                foreach (var option in new[] { Choice.Save, Choice.On, Choice.Off }) {
                    var text = option == Choice.Save ? "As in the save" : option == Choice.On ? "Always on" : "Always off";
                    if (GUILayout.Button(text, option == choice ? chosen : button, GUILayout.Width(110)) && option != choice) Set(field, option);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void Set(string field, Choice choice) {
            var data = PlayerData.instance;
            if (choice == Choice.Save) {
                _choices.Remove(field);
                if (_saved.Original.TryGetValue(field, out var original) && data != null) data.SetBool(field, original);
                _saved.Original.Remove(field);
            }
            else {
                if (!_saved.Original.ContainsKey(field) && data != null) _saved.Original[field] = data.GetBool(field);
                _choices[field] = choice;
            }
            Save();
            Enforce();
        }
    }
}
