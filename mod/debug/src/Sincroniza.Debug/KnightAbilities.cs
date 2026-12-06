using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Turns the knight's abilities on or off from the arena editor. A choice is kept in a file and enforced every
/// frame, so it holds across rooms, deaths and game restarts until it is set back to what the save has.
/// </summary>
public sealed class KnightAbilities
{
    /// <summary>What the save says, forced on, or forced off.</summary>
    public enum Choice { Save, On, Off }

    // An ability is more than the flag the inventory shows: the knight checks a second flag before dashing,
    // wall jumping or crystal dashing, and a spell is a level. A save that earned the ability has all of them
    // set, a new one has none, so each ability sets every field the game reads for it.
    private sealed class Ability
    {
        public string Id;
        public string Name;
        public string[] Flags = new string[0];
        public string Level;

        public bool Has(PlayerData data) => Level != null ? data.GetInt(Level) > 0 : data.GetBool(Flags[0]);

        public bool Matches(PlayerData data, bool on) =>
            Flags.All(flag => data.GetBool(flag) == on) && (Level == null || (data.GetInt(Level) > 0) == on);

        public void Apply(PlayerData data, bool on)
        {
            foreach (string flag in Flags) if (data.GetBool(flag) != on) data.SetBool(flag, on);
            if (Level != null && (data.GetInt(Level) > 0) != on) data.SetInt(Level, on ? 1 : 0);
        }
    }

    private static readonly Ability[] Known = {
        new Ability { Id = "hasDash", Name = "Dash", Flags = new[] { "hasDash", "canDash" } },
        new Ability { Id = "hasShadowDash", Name = "Shade dash", Flags = new[] { "hasShadowDash", "canShadowDash" } },
        new Ability { Id = "hasWalljump", Name = "Wall jump", Flags = new[] { "hasWalljump", "canWallJump" } },
        new Ability { Id = "hasDoubleJump", Name = "Double jump", Flags = new[] { "hasDoubleJump" } },
        new Ability { Id = "hasSuperDash", Name = "Crystal dash", Flags = new[] { "hasSuperDash", "canSuperDash" } },
        new Ability { Id = "hasAcidArmour", Name = "Acid armour", Flags = new[] { "hasAcidArmour" } },
        new Ability { Id = "hasDreamNail", Name = "Dream nail", Flags = new[] { "hasDreamNail" } },
        new Ability { Id = "hasLantern", Name = "Lantern", Flags = new[] { "hasLantern" } },
        new Ability { Id = "screamLevel", Name = "Howling Wraiths", Level = "screamLevel" },
        new Ability { Id = "quakeLevel", Name = "Desolate Dive", Level = "quakeLevel" },
    };

    // The inventory shows the spells only once the knight has one.
    private const string SpellFlag = "hasSpell";
    private static readonly string[] SpellLevels = { "fireballLevel", "quakeLevel", "screamLevel" };

    private readonly string _file;
    private Saved _saved = new Saved();

    // Every field the save had before a choice was forced, so going back to the save gives all of them back.
    private sealed class Saved
    {
        public Dictionary<string, Choice> Choices { get; set; } = new Dictionary<string, Choice>();
        public Dictionary<string, bool> Original { get; set; } = new Dictionary<string, bool>();
        public Dictionary<string, int> OriginalLevels { get; set; } = new Dictionary<string, int>();
        public int? NailDamage { get; set; }
        public int? OriginalNailDamage { get; set; }
    }

    // Each nail upgrade adds this much damage, from the first nail's 5 to the last one's 21.
    private const int NailStep = 4;
    private const int LowestNail = 1;
    private const string NailField = "nailDamage";

    private Dictionary<string, Choice> _choices => _saved.Choices;

    // Passing through walls belongs to this copy only and lasts until turned off or the game closes.
    private readonly NoClip _noClip = new NoClip();

    // Invincibility also belongs to this copy only. It is set again every frame while on, because the game
    // restores the flag it found whenever it lets go of the knight, such as after a cutscene or a transition.
    private bool _invincible;
    private const string InvincibleField = "isInvincible";

    public KnightAbilities(string folder)
    {
        _file = Path.Combine(folder, "abilities.json");
        Load();
        Watch(folder);
    }

    // Both copies of the game on this computer share the file. Told by the system when the other copy writes
    // it, this one reads it again on its next frame, so a choice made in either holds in both.
    private FileSystemWatcher _watcher;
    private volatile bool _changed;

    private void Watch(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            _watcher = new FileSystemWatcher(folder, Path.GetFileName(_file))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };
            _watcher.Changed += (sender, args) => _changed = true;
            _watcher.Created += (sender, args) => _changed = true;
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception error)
        {
            Modding.Logger.LogError($"[Sincroniza Debug] Could not watch {_file}: {error}");
        }
    }

    private void Load()
    {
        if (!File.Exists(_file)) return;
        try
        {
            _saved = JsonConvert.DeserializeObject<Saved>(File.ReadAllText(_file)) ?? new Saved();
            _saved.Original = _saved.Original ?? new Dictionary<string, bool>();
            _saved.OriginalLevels = _saved.OriginalLevels ?? new Dictionary<string, int>();
        }
        catch (Exception error)
        {
            Modding.Logger.LogError($"[Sincroniza Debug] Could not read {_file}: {error}");
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            File.WriteAllText(_file, JsonConvert.SerializeObject(_saved, Formatting.Indented, new Newtonsoft.Json.Converters.StringEnumConverter()));
        }
        catch (Exception error)
        {
            Modding.Logger.LogError($"[Sincroniza Debug] Could not save {_file}: {error}");
        }
    }

    private Choice Of(string id) => _choices.TryGetValue(id, out Choice choice) ? choice : Choice.Save;

    // The game and the shared save write these fields back on loads and room changes, so setting them once
    // would not hold.
    public void Enforce()
    {
        if (_invincible && PlayerData.instance != null && !PlayerData.instance.GetBool(InvincibleField))
        {
            PlayerData.instance.SetBool(InvincibleField, true);
        }
        if (_changed)
        {
            _changed = false;
            Load();
        }
        _noClip.Update();
        PlayerData data = PlayerData.instance;
        if (data == null) return;
        // A nail damage chosen in the panel holds in scenarios too: a fresh save's nail is too weak to end the
        // longer fights in the time a scenario gives them. Going back to the save's damage leaves it to the scenario.
        if (_saved.NailDamage is int nail && data.GetInt(NailField) != nail) SetNail(data, nail);
        // The abilities are chosen for playing by hand; a scenario sets the save it needs, and a forced choice
        // would replace it every frame.
        if (ScenarioSession.Testing) return;
        bool changed = false;
        foreach (Ability ability in Known)
        {
            Choice choice = Of(ability.Id);
            if (choice == Choice.Save) continue;
            bool wanted = choice == Choice.On;
            if (ability.Matches(data, wanted)) continue;
            ability.Apply(data, wanted);
            changed = true;
            Modding.Logger.Log($"[Sincroniza Debug] {ability.Name} turned {(wanted ? "on" : "off")}.");
        }
        if (changed) SyncSpellFlag(data);
    }

    // The nail's attacks read their damage when told it changed, as the game tells them after an upgrade.
    private static void SetNail(PlayerData data, int damage)
    {
        data.SetInt(NailField, damage);
        PlayMakerFSM.BroadcastEvent("UPDATE NAIL DAMAGE");
        Modding.Logger.Log($"[Sincroniza Debug] Nail damage set to {damage}.");
    }

    private void ChangeNail(int steps)
    {
        Load();
        PlayerData data = PlayerData.instance;
        if (data == null) return;
        if (_saved.OriginalNailDamage == null) _saved.OriginalNailDamage = data.GetInt(NailField);
        int current = _saved.NailDamage ?? data.GetInt(NailField);
        _saved.NailDamage = Math.Max(LowestNail, current + steps * NailStep);
        Save();
        Enforce();
    }

    private void NailAsSaved()
    {
        Load();
        PlayerData data = PlayerData.instance;
        if (_saved.OriginalNailDamage is int original && data != null) SetNail(data, original);
        _saved.NailDamage = null;
        _saved.OriginalNailDamage = null;
        Save();
    }

    private static void SyncSpellFlag(PlayerData data)
    {
        bool any = SpellLevels.Any(level => data.GetInt(level) > 0);
        if (data.GetBool(SpellFlag) != any) data.SetBool(SpellFlag, any);
    }

    /// <summary>The abilities tab of the editor's panel: one row per ability, each choice on its own button.</summary>
    public void Draw(GUIStyle head, GUIStyle label, GUIStyle dim, GUIStyle button, GUIStyle chosen)
    {
        GUILayout.BeginVertical();
        GUILayout.Label("Abilities - kept in abilities.json and applied in every room and in both copies", head);
        GUILayout.Space(2);
        foreach (Ability ability in Known)
        {
            Choice choice = Of(ability.Id);
            bool has = PlayerData.instance != null && ability.Has(PlayerData.instance);
            GUILayout.BeginHorizontal();
            GUILayout.Label(ability.Name, label, GUILayout.Width(120));
            GUILayout.Label(has ? "has it" : "lacks it", dim, GUILayout.Width(70));
            foreach (Choice option in new[] { Choice.Save, Choice.On, Choice.Off })
            {
                string text = option == Choice.Save ? "As in the save" : option == Choice.On ? "Always on" : "Always off";
                if (GUILayout.Button(text, option == choice ? chosen : button, GUILayout.Width(110)) && option != choice) Set(ability, option);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Nail damage", label, GUILayout.Width(120));
        int damage = PlayerData.instance != null ? PlayerData.instance.GetInt(NailField) : 0;
        GUILayout.Label(damage.ToString(), dim, GUILayout.Width(70));
        if (GUILayout.Button("As in the save", _saved.NailDamage == null ? chosen : button, GUILayout.Width(110)) && _saved.NailDamage != null) NailAsSaved();
        if (GUILayout.Button("-", button, GUILayout.Width(40))) ChangeNail(-1);
        if (GUILayout.Button("+", button, GUILayout.Width(40))) ChangeNail(1);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Through walls", label, GUILayout.Width(120));
        GUILayout.Label("this copy; move with the directions, dash for speed", dim);
        if (GUILayout.Button(_noClip.On ? "On" : "Off", _noClip.On ? chosen : button, GUILayout.Width(110))) _noClip.Toggle();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Invincible", label, GUILayout.Width(120));
        GUILayout.Label("this copy; can be switched during a fight", dim);
        if (GUILayout.Button(_invincible ? "On" : "Off", _invincible ? chosen : button, GUILayout.Width(110))) ToggleInvincible();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.EndVertical();
    }

    private void ToggleInvincible()
    {
        _invincible = !_invincible;
        if (PlayerData.instance != null) PlayerData.instance.SetBool(InvincibleField, _invincible);
    }

    private void Set(Ability ability, Choice choice)
    {
        // Read first, so what the other copy chose meanwhile is kept and not written over.
        Load();
        PlayerData data = PlayerData.instance;
        if (choice == Choice.Save)
        {
            _choices.Remove(ability.Id);
            Restore(ability, data);
        }
        else
        {
            Remember(ability, data);
            _choices[ability.Id] = choice;
        }
        Save();
        Enforce();
        if (data != null) SyncSpellFlag(data);
    }

    private void Remember(Ability ability, PlayerData data)
    {
        if (data == null) return;
        foreach (string flag in ability.Flags)
            if (!_saved.Original.ContainsKey(flag)) _saved.Original[flag] = data.GetBool(flag);
        if (ability.Level != null && !_saved.OriginalLevels.ContainsKey(ability.Level))
            _saved.OriginalLevels[ability.Level] = data.GetInt(ability.Level);
    }

    private void Restore(Ability ability, PlayerData data)
    {
        foreach (string flag in ability.Flags)
        {
            if (_saved.Original.TryGetValue(flag, out bool original) && data != null) data.SetBool(flag, original);
            _saved.Original.Remove(flag);
        }
        if (ability.Level == null) return;
        if (_saved.OriginalLevels.TryGetValue(ability.Level, out int level) && data != null) data.SetInt(ability.Level, level);
        _saved.OriginalLevels.Remove(ability.Level);
    }
}
