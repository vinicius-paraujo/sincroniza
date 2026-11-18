using System;
using System.IO;
using System.Linq;
using Modding;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug
{
    /// <summary>
    /// Records the ways out of the arenas as the developer walks them, for the knights that give up waiting to
    /// follow. F3 opens a panel listing every fight Sincroniza supports, grouped by family, and what is kept for
    /// each, where a fight is chosen and visited; one whose knights wait in an area is also given one way out or
    /// one for each side, previewed, played as in normal play or recorded again;
    /// closed, the game plays as usual under a line saying what is being collected. F7 starts and stops a
    /// recording without opening the panel, so a way out is walked in one go.
    /// </summary>
    public sealed class RetreatRecorderKey : MonoBehaviour
    {
        private const KeyCode Record = KeyCode.F7;
        // F6 and F8 belong to the flight capture, which runs alongside.
        private const KeyCode PanelKey = KeyCode.F3;

        // Open while the developer works the panel; the knight takes no commands meanwhile.
        private bool _panel;
        private Vector2 _scroll;

        private static RetreatRecorderKey _instance;

        private RetreatCollection _collection;
        private bool _closed;
        private Text _text;
        private string _note = "";

        public static void Install()
        {
            var obj = new GameObject("Sincroniza Debug Retreat Recorder");
            DontDestroyOnLoad(obj);
            _instance = obj.AddComponent<RetreatRecorderKey>();
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) => _instance._loaded = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => _instance.Forget(scene.name);
            // Leaving a room writes its state, and some rooms read it while they load, before the load is reported;
            // the room travelled to is forgotten right after the one left is written.
            On.GameManager.SaveLevelState += (orig, game) =>
            {
                orig(game);
                var item = _instance._forgetting;
                if (item == null) return;
                // Leaving the arena itself: what it stores now is the session's own, so a fight won stays won.
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == item.Scene) _instance._forgetting = null;
                else ForgetRoom(item);
            };
            // Something can store the arena's state again between the clearing and the load, such as the
            // multiplayer save; until the knight is in the arena, every read of it finds nothing stored.
            On.SceneData.FindMyState_PersistentBoolData += (orig, data, wanted) =>
                _instance._forgetting != null && wanted != null && _instance.Forgotten(wanted.sceneName) ? null : orig(data, wanted);
            On.SceneData.FindMyState_PersistentIntData += (orig, data, wanted) =>
                _instance._forgetting != null && wanted != null && _instance.Forgotten(wanted.sceneName) ? null : orig(data, wanted);
            _instance._text = Label(obj.transform);
        }

        /// <summary>
        /// Opens the editor as the panel key does, for a scripted run. There is a single editor with a single way
        /// of working, so whoever is at the controls has every arena and every option however it was opened.
        /// </summary>
        public static void Open()
        {
            _instance._closed = false;
            _instance.OpenCollection();
            var hero = HeroController.instance;
            if (hero != null && _instance._collection != null) _instance.Panel(true, hero);
        }

        // With two copies of the game, one leads and the other follows it to the same arena and the same mode, so
        // both knights are always in the same room under the same rules: a fight starts only when every knight can
        // reach it, and the room is run by whichever copy entered it first.
        private RecorderLink _link;

        // Kept apart from any arena: what the knight can do holds everywhere, with the editor open or not.
        private readonly KnightAbilities _abilities = new KnightAbilities(Folder);
        private bool Following => _link != null && _link.Follows;

        private string _travelledTo;

        private readonly Sincroniza.Client.Barrier.WaitRetreat _preview = new Sincroniza.Client.Barrier.WaitRetreat();
        // The room entered as in normal play: the fight is not held, nothing is drawn and the knight can be hurt,
        // with the boss alive as on a first visit.
        private bool _live;
        private bool _wasInvincible;

        /// <summary>True once a collection was opened and then closed after its last way out.</summary>
        public static bool Closed => _instance._closed;

        private void OpenCollection()
        {
            if (_collection != null) return;
            var catalog = WithPending(EmbeddedBossLoader.Load(new ModLog()));
            _collection = RetreatCollection.For(catalog, Resource<FamilyList>("fight-families.json")?.Families,
                Resource<System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>>("fight-doors.json"));
            _defeats = Resource<System.Collections.Generic.Dictionary<string, Defeat>>("fight-defeats.json");
            Reload();
            // A following copy stays where it is until the leading one says where to go.
            _travelledTo = Following && !_collection.Done ? $"{_collection.Index}|{_collection.Current.FightId}" : null;
            _note = "";
            // Recording is about where a knight can go, not about surviving the room, and a death would throw
            // the knight out of the arena being collected.
            _wasInvincible = PlayerData.instance.GetBool("isInvincible");
            PlayerData.instance.SetBool("isInvincible", true);
            _live = false;
            if (_collection.Done) Close();
        }

        // What the save keeps of each won fight beyond the room itself, cleared on every visit so a fight is
        // always met as on a first one, whichever way it is entered.
        private sealed class Defeat
        {
            public System.Collections.Generic.List<string> Bools { get; set; } = new System.Collections.Generic.List<string>();
            public System.Collections.Generic.List<string> Ints { get; set; } = new System.Collections.Generic.List<string>();

            // Some rooms only hold their fight once another is won, such as a rematch, so those flags are set.
            public System.Collections.Generic.List<string> Trues { get; set; } = new System.Collections.Generic.List<string>();

            // Counters that must keep a value other than zero for the fight to be there, such as kills still owed.
            public System.Collections.Generic.Dictionary<string, int> Values { get; set; } = new System.Collections.Generic.Dictionary<string, int>();
        }

        private System.Collections.Generic.Dictionary<string, Defeat> _defeats;

        private Defeat DefeatOf(RetreatItem item) =>
            _defeats != null && _defeats.TryGetValue(item.FightId, out var defeat) ? defeat : new Defeat();

        // Fights whose card has not given them a fight file yet are listed too, so every arena still to come can be
        // recorded in one session; the editor holds their start itself, since the mod does not know them.
        private static BossCatalog WithPending(BossCatalog catalog)
        {
            var pending = Resource<System.Collections.Generic.List<BossFight>>("pending-fights.json") ?? new System.Collections.Generic.List<BossFight>();
            return new BossCatalog(catalog.All.Concat(pending.Where(fight => catalog.All.All(known => known.Id != fight.Id))));
        }

        private sealed class FamilyList
        {
            public System.Collections.Generic.List<FightFamily> Families { get; set; }
        }

        // The families and the doors of the rooms travel with this mod, so the panel can group every fight and
        // enter the rooms of fights that keep no door of their own.
        private static T Resource<T>(string name) where T : class
        {
            try
            {
                using (var stream = typeof(RetreatRecorderKey).Assembly.GetManifestResourceStream("Sincroniza.Debug." + name))
                {
                    if (stream == null) return null;
                    using (var reader = new StreamReader(stream)) return JsonConvert.DeserializeObject<T>(reader.ReadToEnd());
                }
            }
            catch (Exception error)
            {
                Modding.Logger.LogError($"[Sincroniza Debug] Could not read {name}: {error}");
                return null;
            }
        }

        private void Close()
        {
            if (_link != null && !_link.Follows) _link.Share(new RecorderLink.State { Done = true });
            StopPreview();
            Release(resume: true);
            _live = false;
            PlayerData.instance.SetBool("isInvincible", _wasInvincible);
            _collection = null;
            _closed = true;
        }

        // Set once is not enough: other parts of the game restore what they found when they let go of the
        // knight, and a single hit knocks it back and spoils the points being recorded.
        private void Guard()
        {
            if (_collection == null || _live || PlayerData.instance.GetBool("isInvincible")) return;
            Modding.Logger.Log($"[Sincroniza Debug] The knight was found vulnerable in {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}; made invincible again.");
            PlayerData.instance.SetBool("isInvincible", true);
        }

        private static string Folder => Path.Combine(Application.persistentDataPath, "Sincroniza Recordings");

        private void Update()
        {
            var hero = HeroController.instance;
            if (hero == null)
            {
                _text.enabled = false;
                return;
            }
            _abilities.Enforce();

            if (_collection == null)
            {
                // Nothing shows until the first press, so normal debug runs are not covered by the overlay.
                if (!Input.GetKeyDown(PanelKey)) return;
                OpenCollection();
                if (_collection == null) return;
                Panel(true, hero);
            }
            else if (Following)
            {
                if (Input.GetKeyDown(PanelKey)) Panel(!_panel, hero);
                Follow();
                LeaveFor();
            }
            else
            {
                Keys(hero);
                Arrive(hero);
                if (_link != null) Tell();
            }

            Guard();
            Travel();
            Hold();
            Watch(hero);
            Persist(_collection?.Current);
            if (_collection?.Recording != null) _collection.Recording.Sample(Sample(hero));
            _text.enabled = _collection != null;
            if (_collection != null) _text.text = Screen();
        }

        private void Keys(HeroController hero)
        {
            if (Input.GetKeyDown(PanelKey)) Panel(!_panel, hero);
            // The base is moved with the room in view, where the drawn area shows where the arena really is.
            var item = _collection?.Current;
            if (item != null && !item.HasArea) item = null;
            // Held keys keep changing the area, a step at a time, so a large arena needs no long run of presses.
            if (item != null && Repeats(KeyCode.PageUp)) item.Lift(1);
            if (item != null && Repeats(KeyCode.PageDown)) item.Lift(-1);
            if (item != null && Repeats(KeyCode.KeypadPlus)) item.Adjust(1);
            if (item != null && Repeats(KeyCode.KeypadMinus)) item.Adjust(-1);
            // Each edge on its own pair of keys, the left one on the left of the pad, so neither drags the other.
            if (item != null && Repeats(KeyCode.Insert)) item.SpreadLeft(1);
            if (item != null && Repeats(KeyCode.Delete)) item.SpreadLeft(-1);
            if (item != null && Repeats(KeyCode.Home)) item.SpreadRight(-1);
            if (item != null && Repeats(KeyCode.End)) item.SpreadRight(1);
            if (item != null && Input.GetKeyDown(KeyCode.F8)) KeepArrival(item, hero);
            if (item != null && Input.GetKeyDown(KeyCode.F9)) ToArena(item, hero);
            if (item != null && item.Anchored && Input.GetKeyDown(KeyCode.F10)) MarkAnchor(item, hero);
            if (!Input.GetKeyDown(Record) || _live || _preview.Active || _collection.Done || !_collection.Current.HasArea) return;
            if (_collection.Recording != null) Save(hero);
            else
            {
                Panel(false, hero);
                _collection.Begin();
                _note = "";
            }
        }

        private void Panel(bool open, HeroController hero)
        {
            if (_panel == open) return;
            _panel = open;
            // A preview or a recording drives the knight itself; the panel only keeps the player's hands off it.
            if (open) hero.IgnoreInput();
            else hero.AcceptInput();
            // The Modding API decides the cursor on every GUI event and the last hook wins; joining when the panel
            // opens puts this one after the reconnection screen's, so the two never fight over each event.
            ModHooks.CursorHook -= ShowCursor;
            if (open) ModHooks.CursorHook += ShowCursor;
            Cursor.visible = open || (GameManager.instance != null && GameManager.instance.isPaused);
        }

        private static void ShowCursor()
        {
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            ModHooks.CursorHook -= ShowCursor;
        }

        // Plays the kept way out as a knight giving up would walk it: put back where the recording began, with no
        // control, following the recording to its end.
        private void StartPreview(HeroController hero)
        {
            var item = _collection.Current;
            var path = _collection.Kept;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (item == null || path == null || path.Count == 0 || scene != item.Scene) return;
            var start = path[0];
            hero.transform.position = new Vector3(start.X, start.Y, hero.transform.position.z);
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
            var gate = Settings(item);
            gate.Path = path;
            var span = Sincroniza.Client.Barrier.WaitGate.Span(gate);
            System.Func<Vector2, bool> inside = position => span != null
                && WaitArea.Contains(span.Value.xMin, span.Value.xMax, span.Value.yMin, item.Height, position.x, position.y, item.Below, item.Raise, item.WidenLeft, item.WidenRight);
            _note = _preview.Begin(gate, inside) ? "" : "The preview could not start.";
        }

        // Enters the room anew through its door, which resets it and the boss as on a first visit: in normal
        // play to see how it behaves, or back to recording.
        private void Enter(bool live)
        {
            _live = live;
            PlayerData.instance.SetBool("isInvincible", live ? _wasInvincible : true);
            _travelledTo = null;
            _note = "";
        }

        private int _visit;

        // A journey told to the following copy once this one stands in the room. Entering together, HKMP passes
        // the room between the two while both load it, and the copy that ends up a guest never learns that the
        // battle gates are open: their copies keep the collision of a closed gate and wall the knight out.
        private RecorderLink.State _untold;
        private bool _loaded;

        private void Tell()
        {
            if (_untold == null || !_loaded || !Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _collection?.Current?.Scene) return;
            _link.Share(_untold);
            _untold = null;
        }

        // Somewhere no arena of the collection is, to wait while the leading copy enters on its own.
        private const string Aside = "Town";
        private const string AsideDoor = "left1";
        private RecorderLink.State _leaving;

        // Steps out of the arena the leading copy is about to enter, and says so once outside.
        private void LeaveFor()
        {
            if (_leaving == null || !Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene == _leaving.Scene)
            {
                Release();
                Go(Aside, AsideDoor);
                return;
            }
            _link.Report(_leaving.Visit, scene);
            _leaving = null;
        }

        // Goes wherever the leading copy last went, in the mode it went there in.
        private void Follow()
        {
            var state = _link.Next();
            if (state == null) return;
            if (state.Done)
            {
                Close();
                return;
            }
            if (state.Leave)
            {
                _leaving = state;
                return;
            }
            _collection.Seek(state.Index);
            if (state.Live) Apply(state.FightId, state.Path, state.LeftPath, state.RightPath, state.Height, state.Fork, state.Raise, state.WidenLeft, state.WidenRight, state.Anchor);
            Enter(state.Live);
        }

        // Normal play reads the fights the mod carries, which know nothing yet of the way out just recorded; a
        // knight giving up there would be walked straight at the door instead. The kept one is put in their place
        // for the rest of the session.
        private static void Apply(string fightId, System.Collections.Generic.List<RetreatPoint> path,
            System.Collections.Generic.List<RetreatPoint> left, System.Collections.Generic.List<RetreatPoint> right, float height, bool fork, float raise, float widenLeft, float widenRight,
            ArenaSpot anchor = null)
        {
            var client = Steps.BarrierProbe.Client;
            if (client == null) return;
            var starts = Modding.ReflectionHelper.GetField<Sincroniza.Client.Barrier.BarrierClient, Sincroniza.Client.Barrier.FightStarts>(client, "_starts");
            var fight = starts?.Fight(fightId);
            // A fight whose area is only being marked has no wait gate in the mod yet; it plays with the one marked.
            if (fight != null && fight.WaitGate == null && anchor != null) fight.WaitGate = new WaitGateSettings();
            var gate = fight?.WaitGate;
            if (gate == null) return;
            if (anchor != null) gate.Anchor = anchor;
            gate.Path = path ?? new System.Collections.Generic.List<RetreatPoint>();
            gate.LeftPath = left ?? new System.Collections.Generic.List<RetreatPoint>();
            gate.RightPath = right ?? new System.Collections.Generic.List<RetreatPoint>();
            gate.Height = height;
            gate.Fork = fork;
            gate.Raise = raise;
            gate.WidenLeft = widenLeft;
            gate.WidenRight = widenRight;
            Modding.Logger.Log($"[Sincroniza Debug] Ways out of {fightId} in play: single {gate.Path.Count}, left {gate.LeftPath.Count}, right {gate.RightPath.Count} points, height {height}, fork {fork}.");
        }

        private void StopPreview()
        {
            if (!_preview.Active) return;
            _preview.Finish();
            _note = "Preview stopped.";
        }

        private void Watch(HeroController hero)
        {
            if (_preview.Active && _preview.Tick()) _note = "Preview ended.";
        }

        private static string SideName(RetreatSide side) =>
            side == RetreatSide.Left ? "left way out" : side == RetreatSide.Right ? "right way out" : "way out";

        // The line kept on screen with the panel closed.
        private string Screen()
        {
            if (_collection.Done) return $"Every way out is recorded, in {Folder}. {Record}: close.";
            var item = _collection.Current;
            var side = SideName(_collection.Side);
            if (Following) return $"{item.FightId}: following the other copy ({(_live ? "normal play" : "recording")}).";
            var note = _note.Length > 0 ? $"  {_note}" : "";
            if (_live) return $"{item.FightId}: normal play, the fight not held. {PanelKey}: panel{note}";
            if (_preview.Active) return $"{item.FightId}: previewing the {side}. {PanelKey}: panel{note}";
            if (_collection.Recording != null)
            {
                var recording = _collection.Recording;
                var action = recording.LastAction.Length > 0 ? $", last ability {recording.LastAction}" : "";
                return $"Recording - {item.FightId} - {side} - {recording.Points.Count} points{action} - {Record}: stop{note}";
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene != item.Scene) return $"{item.FightId}: {(item.Door.Length > 0 ? "taking the knight to" : "go to")} {item.Scene}. {PanelKey}: panel{note}";
            var state = _collection.Kept != null ? $"{side} kept" : $"{side} missing";
            return $"{item.FightId} - {state} - {Record}: record - {PanelKey}: panel{note}";
        }

        // The panel is laid out for the test resolution and scaled to the screen.
        private const float LayoutWidth = 640f, LayoutHeight = 360f;
        private GUIStyle _box, _label, _dim, _ok, _pending, _button, _chosen, _head;

        private static readonly Color Amber = new Color(0.92f, 0.70f, 0.24f);
        private static readonly Color Light = new Color(0.93f, 0.90f, 0.93f);
        private static readonly Color Dim = new Color(0.61f, 0.56f, 0.61f);
        private static readonly Color Ok = new Color(0.50f, 0.78f, 0.48f);

        // A system font drawn at its own size reads far better at the test resolution than the built-in Arial.
        private static Font _font;
        private static Font PanelFont => _font != null ? _font : _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial" }, 12);

        private const float RowHeight = 20f;

        private static GUIStyle Style(Color color, int size = 11)
        {
            var style = new GUIStyle(GUI.skin.label) { font = PanelFont, fontSize = size, wordWrap = false, padding = new RectOffset(2, 2, 2, 2), alignment = TextAnchor.MiddleLeft };
            style.normal.textColor = color;
            return style;
        }

        private void Styles()
        {
            if (_box != null) return;
            _box = new GUIStyle(GUI.skin.box);
            _box.normal.background = Fill(new Color(0.08f, 0.06f, 0.05f, 0.94f));
            _label = Style(Light);
            _dim = Style(Dim);
            _ok = Style(Ok);
            _pending = Style(Amber);
            _head = Style(Amber, 12);
            _head.fontStyle = FontStyle.Bold;
            _button = new GUIStyle(GUI.skin.button) { font = PanelFont, fontSize = 11, padding = new RectOffset(8, 8, 3, 3), margin = new RectOffset(2, 2, 2, 2), fixedHeight = RowHeight };
            _button.normal.background = Fill(new Color(0.16f, 0.13f, 0.09f));
            _button.hover.background = Fill(new Color(0.27f, 0.21f, 0.14f));
            _button.normal.textColor = _button.hover.textColor = Light;
            _chosen = new GUIStyle(_button);
            _chosen.normal.background = _chosen.hover.background = Fill(new Color(0.23f, 0.18f, 0.13f));
            _chosen.normal.textColor = _chosen.hover.textColor = Amber;
            _tab = new GUIStyle(_button) { fontSize = 12, fixedHeight = 22f };
            _tabChosen = new GUIStyle(_chosen) { fontSize = 12, fixedHeight = 22f };
        }

        private GUIStyle _tab, _tabChosen;

        // Arenas and abilities each get the whole panel, so nothing is squeezed and every button is large enough to hit.
        private enum Tab { Arenas, Abilities }
        private Tab _shown = Tab.Arenas;

        private void Tabs()
        {
            GUILayout.BeginHorizontal();
            foreach (var tab in new[] { Tab.Arenas, Tab.Abilities })
            {
                if (GUILayout.Button(tab.ToString(), tab == _shown ? _tabChosen : _tab, GUILayout.Width(110))) _shown = tab;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        private static Texture2D Fill(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private void OnGUI()
        {
            if (!_panel || _collection == null) return;
            var hero = HeroController.instance;
            if (hero == null) return;
            Styles();
            var scale = Mathf.Min(UnityEngine.Screen.width / LayoutWidth, UnityEngine.Screen.height / LayoutHeight);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(0, 0, LayoutWidth, LayoutHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var area = new Rect(8, 8, LayoutWidth - 16, LayoutHeight - 16);
            GUI.Box(area, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(area.x + 4, area.y + 4, area.width - 8, area.height - 8));
            Tabs();
            var height = area.height - 8 - 30;
            if (_shown == Tab.Abilities) _abilities.Draw(_head, _label, _dim, _button, _chosen);
            else if (Following) Copies(hero);
            else
            {
                GUILayout.BeginHorizontal();
                FightList(area.width * 0.36f, height);
                GUILayout.Space(6);
                FightDetail(hero, height);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }

        private void FightList(float width, float height)
        {
            GUILayout.BeginVertical(GUILayout.Width(width), GUILayout.Height(height));
            var items = _collection.Items;
            var waits = items.Where(item => item.HasArea).ToList();
            var ready = waits.Count(item => item.Sides.All(side => _collection.KeptFor(item, side) != null));
            GUILayout.Label($"{items.Count} fights - waits ready: {ready} of {waits.Count}", _head);
            _scroll = GUILayout.BeginScrollView(_scroll);
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var chosen = i == _collection.Index;
                if (i == 0 || items[i - 1].Family != item.Family)
                    GUILayout.Label(item.Family.Length > 0 ? $"Family of {item.Family}" : "No family", _dim);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(item.BaseCase ? item.FightId + " (base)" : item.FightId, chosen ? _chosen : _button, GUILayout.Width(width * 0.6f))) Pick(i);
                GUILayout.FlexibleSpace();
                if (!item.HasArea) GUILayout.Label("no area", _dim);
                foreach (var side in item.Sides)
                {
                    var kept = _collection.KeptFor(item, side) != null;
                    var name = side == RetreatSide.Left ? "left" : side == RetreatSide.Right ? "right" : kept ? "single" : "missing";
                    GUILayout.Label(name, kept ? _ok : _pending);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void FightDetail(HeroController hero, float height)
        {
            GUILayout.BeginVertical(GUILayout.Height(height));
            if (_collection.Done)
            {
                GUILayout.Label("Every way out is kept.", _head);
                if (GUILayout.Button("Close the collection", _button))
                {
                    Panel(false, hero);
                    Close();
                }
                GUILayout.EndVertical();
                return;
            }
            var item = _collection.Current;
            GUILayout.Label($"{item.FightId} - {item.Scene}", _head);
            if (item.HasArea) AreaRows(hero, item);
            else
            {
                GUILayout.Label("Each player begins this fight on their own; it has no waiting area or way out.", _dim);
                GUILayout.Space(4);
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Room", _dim, GUILayout.Width(60));
            if (item.Door.Length > 0 && GUILayout.Button("Go to the fight", _button))
            {
                StopPreview();
                _travelledTo = null;
            }
            if (_live)
            {
                if (GUILayout.Button("Back to recording", _chosen)) Enter(false);
            }
            else if (!item.HasArea || item.Sides.Any(side => _collection.KeptFor(item, side) != null))
            {
                if (GUILayout.Button("Play normally", _button))
                {
                    StopPreview();
                    ApplyKept(item);
                    Panel(false, hero);
                    Enter(true);
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Copies(hero);
            GUILayout.FlexibleSpace();
            if (_note.Length > 0) GUILayout.Label(_note, _pending);
            GUILayout.Label($"{PanelKey}: close the panel - {Record}: start and stop recording - saved as it changes", _dim);
            GUILayout.EndVertical();
        }

        // The mode, the ways out and the area of an arena whose knights wait in it.
        private void AreaRows(HeroController hero, RetreatItem item)
        {
            if (item.Anchored)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Anchor", _dim, GUILayout.Width(60));
                GUILayout.Label(item.Anchor == null ? "not marked: no gates bound this arena" : $"x {item.Anchor.X:0.0}, y {item.Anchor.Y:0.0}",
                    item.Anchor == null ? _pending : _label);
                if (GUILayout.Button("Mark here", _button)) MarkAnchor(item, hero);
                GUILayout.Label("(F10)", _dim);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mode", _dim, GUILayout.Width(60));
            if (GUILayout.Button("One way out", item.TwoSided ? _button : _chosen) && item.TwoSided) Sided(false);
            var sides = item.TwoSided && !item.Fork;
            if (GUILayout.Button("Two sides", sides ? _chosen : _button) && !sides) Sided(true);
            if (GUILayout.Button("Fork", item.Fork ? _chosen : _button) && !item.Fork) Forked();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            foreach (var side in item.Sides) Exit(hero, item, side);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Area", _dim, GUILayout.Width(60));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(26)), "h-")) item.Adjust(-1);
            GUILayout.Label(item.Height < 0f ? "no height limit" : $"height {item.Height:0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(26)), "h+")) item.Adjust(1);
            GUILayout.Label("(num -/+)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("", _dim, GUILayout.Width(60));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(26)), "b-")) item.Lift(-1);
            GUILayout.Label($"base +{item.Raise:0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(26)), "b+")) item.Lift(1);
            GUILayout.Label("(PgDn/PgUp)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            // The left edge on the left of the row and the right edge on the right, each moved outwards by "+".
            GUILayout.BeginHorizontal();
            GUILayout.Label("", _dim, GUILayout.Width(60));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(26)), "l-")) item.SpreadLeft(-1);
            GUILayout.Label($"left edge {item.WidenLeft:+0.0;-0.0;0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(26)), "l+")) item.SpreadLeft(1);
            GUILayout.Label("(Del/Ins)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            // Each edge on a row of its own: side by side they run past the panel at the test resolution.
            GUILayout.BeginHorizontal();
            GUILayout.Label("", _dim, GUILayout.Width(60));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(26)), "r-")) item.SpreadRight(-1);
            GUILayout.Label($"right edge {item.WidenRight:+0.0;-0.0;0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(26)), "r+")) item.SpreadRight(1);
            GUILayout.Label("(Home/End)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        // With two copies of the game on this computer, one leads and the other follows; chosen here, from the
        // same panel, never by how the editor was opened.
        private void Copies(HeroController hero)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Copies", _dim, GUILayout.Width(60));
            if (GUILayout.Button("Alone", _link == null ? _chosen : _button) && _link != null) Link(null, hero);
            var leads = _link != null && !_link.Follows;
            if (GUILayout.Button("Lead the other", leads ? _chosen : _button) && !leads) Link(RecorderLink.Lead(), hero);
            if (GUILayout.Button("Follow the other", Following ? _chosen : _button) && !Following) Link(RecorderLink.Follow(), hero);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void Link(RecorderLink link, HeroController hero)
        {
            StopPreview();
            _link = link;
            _untold = null;
            _leaving = null;
            _askedFor = null;
            // Following waits where it stands for the leading copy; leading or alone, the current arena is entered.
            _travelledTo = Following && !_collection.Done ? $"{_collection.Index}|{_collection.Current.FightId}" : null;
            _note = "";
            if (Following) Panel(false, hero);
        }

        private void Exit(HeroController hero, RetreatItem item, RetreatSide side)
        {
            var kept = _collection.KeptFor(item, side);
            GUILayout.BeginHorizontal();
            var name = side == RetreatSide.Left ? "Left" : side == RetreatSide.Right ? "Right" : "Way out";
            GUILayout.Label(name, _dim, GUILayout.Width(60));
            GUILayout.Label(kept != null ? $"kept, {kept.Count} points" : "missing", kept != null ? _ok : _pending, GUILayout.Width(110));
            if (kept != null && GUILayout.Button("Preview", _button))
            {
                StopPreview();
                _collection.Choose(side);
                StartPreview(hero);
                if (_preview.Active) Panel(false, hero);
            }
            if (!_live && GUILayout.Button(kept != null ? "Record again" : "Record", kept != null ? _button : _chosen))
            {
                StopPreview();
                _collection.Choose(side);
                _collection.Restart();
                _note = $"Stand deep in the arena, where a knight waits, and press {Record}.";
                Panel(false, hero);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void Pick(int index)
        {
            if (index == _collection.Index) return;
            StopPreview();
            if (_live) Enter(false);
            _collection.Seek(index);
            _note = "";
        }

        private void Sided(bool twoSided)
        {
            StopPreview();
            _collection.SetTwoSided(twoSided);
            _note = twoSided ? "Record a way out for each side the arena is reached from." : "";
        }

        private void Forked()
        {
            StopPreview();
            _collection.SetFork();
            _note = "Record a way out from each half of the room: left half and right half.";
        }

        // The ways out kept for an arena, as normal play will read them.
        private void ApplyKept(RetreatItem item) => Apply(item.FightId, Kept(item, RetreatSide.Single),
            Kept(item, RetreatSide.Left), Kept(item, RetreatSide.Right), item.Height, item.Fork, item.Raise, item.WidenLeft, item.WidenRight, item.Anchor);

        private System.Collections.Generic.List<RetreatPoint> Kept(RetreatItem item, RetreatSide side) =>
            item.Sides.Contains(side) ? _collection.KeptFor(item, side) : null;

        // Brings the knight to the current arena once per way out, through its door, with the room and the
        // boss as a player first meets them. Going back to the previous way out brings it there again.
        private void Travel()
        {
            var item = _collection?.Current;
            if (item == null || item.Door.Length == 0) return;
            var key = $"{_collection.Index}|{item.FightId}";
            if (_travelledTo == key) return;
            if (!Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            if (!FollowerOut(key, item)) return;
            _travelledTo = key;
            var defeat = DefeatOf(item);
            var cleared = item.FalseFields.Concat(defeat.Bools).Distinct().ToList();
            var zeroed = defeat.Ints.ToDictionary(name => name, name => 0);
            foreach (var value in defeat.Values) zeroed[value.Key] = value.Value;
            foreach (var field in cleared) PlayerData.instance.SetBool(field, false);
            foreach (var field in defeat.Trues) PlayerData.instance.SetBool(field, true);
            foreach (var field in zeroed) PlayerData.instance.SetInt(field.Key, field.Value);
            _forgetting = item;
            // The copy that runs the server also clears what the session's shared save holds of the room.
            if (_link == null || !_link.Follows)
            {
                try
                {
                    Steps.SharedSave.Forget(new[] { item.Scene, item.Scene + "_boss" }, cleared, zeroed, defeat.Trues);
                }
                catch (System.Exception error)
                {
                    Modding.Logger.LogWarn($"[Sincroniza Debug] The shared save kept {item.Scene}: {error.GetType().Name}");
                }
            }
            Release();
            _visit++;
            _loaded = false;
            // Some rooms load their arena only for a knight that walked in through a given passage of the room before.
            if (item.From.Length > 0) TransitionPoint.lastEntered = item.From;
            if (_link != null && !_link.Follows)
                _untold = (new RecorderLink.State
                {
                    Index = _collection.Index,
                    FightId = item.FightId,
                    Live = _live,
                    Visit = _visit,
                    Path = _live ? Kept(item, RetreatSide.Single) : null,
                    Height = item.Height,
                    LeftPath = _live ? Kept(item, RetreatSide.Left) : null,
                    RightPath = _live ? Kept(item, RetreatSide.Right) : null,
                    Fork = item.Fork,
                    Raise = item.Raise,
                    WidenLeft = item.WidenLeft,
                    WidenRight = item.WidenRight,
                    Anchor = item.Anchor,
                });
            Go(item.Scene, item.Door);
        }

        // The room is forgotten once its new copy is loaded and before its objects read what was stored: the
        // game writes a room's state as it leaves it, so a fight won there would come back as already won.
        private RetreatItem _forgetting;

        private void Forget(string loaded)
        {
            if (_forgetting == null || !Forgotten(loaded)) return;
            ForgetRoom(_forgetting);
            StartCoroutine(Unset(loaded));
        }

        // Some arenas still come in marked as done, from wherever their state is kept. Their objects read it as
        // they start, and their machines look at it only a frame later; cleared in between, the room behaves as
        // on a first visit, whatever kept it.
        private System.Collections.IEnumerator Unset(string loaded)
        {
            // A few frames: a lever that comes in pulled tells the arena it is done a frame after it starts, and a
            // machine that already took the done branch is started over.
            for (var frame = 0; frame < 4; frame++)
            {
                yield return null;
                foreach (var item in FindObjectsOfType<PersistentBoolItem>())
                {
                    if (item.gameObject.scene.name != loaded) continue;
                    if (item.persistentBoolData != null) item.persistentBoolData.activated = false;
                    foreach (var machine in item.GetComponents<PlayMakerFSM>())
                    {
                        var activated = machine.FsmVariables.FindFsmBool("Activated");
                        // Told by the lever, an arena takes its done branch with its own flag still down.
                        var done = machine.ActiveStateName == "Activate" || machine.ActiveStateName == "Activated";
                        if (activated == null || (!activated.Value && !done)) continue;
                        activated.Value = false;
                        var from = machine.ActiveStateName;
                        machine.SetState(machine.Fsm.StartState);
                        Modding.Logger.Log($"[Sincroniza Debug] {item.name} in {loaded} came in done at {from}; started over.");
                    }
                }
            }
        }

        private bool Forgotten(string scene) => _forgetting != null && (scene == _forgetting.Scene || scene == _forgetting.Scene + "_boss");

        // Clears what the game stored of the arena, so it comes back as on a first visit.
        private static void ForgetRoom(RetreatItem item)
        {
            var data = SceneData.instance;
            if (data == null) return;
            bool Arena(string scene) => scene == item.Scene || scene == item.Scene + "_boss";
            data.persistentBoolItems.RemoveAll(entry => Arena(entry.sceneName));
            data.persistentIntItems.RemoveAll(entry => Arena(entry.sceneName));
            data.geoRocks.RemoveAll(entry => Arena(entry.sceneName));
        }

        private static void Go(string scene, string door) => GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
        {
            SceneName = scene,
            EntryGateName = door,
            EntryDelay = 0f,
            WaitForSceneTransitionCameraFade = true,
            Visualization = GameManager.SceneLoadVisualizations.Default,
        });

        // A following copy that does not answer, such as one that was closed, must not keep this one waiting.
        private const float LeaveLimit = 30f;
        private string _askedFor;
        private float _askedAt;

        // Asks the following copy out of the arena and holds the journey until it is outside.
        private bool FollowerOut(string key, RetreatItem item)
        {
            if (_link == null || _link.Follows) return true;
            if (_askedFor != key)
            {
                _askedFor = key;
                _askedAt = Time.unscaledTime;
                _visit++;
                _link.Share(new RecorderLink.State { Index = _collection.Index, FightId = item.FightId, Visit = _visit, Leave = true, Scene = item.Scene });
                _note = "Waiting for the other copy to leave the room...";
                return false;
            }
            if (_link.Left(_visit, item.Scene) || Time.unscaledTime - _askedAt > LeaveLimit)
            {
                _askedFor = null;
                _note = "";
                return true;
            }
            return false;
        }

        private readonly System.Collections.Generic.List<PlayMakerFSM> _held = new System.Collections.Generic.List<PlayMakerFSM>();

        // The boss stays alive, as when a player first walks in, but its fight must not begin while the way
        // out is walked; a machine that is not running never hears the arena's trigger.
        private void Hold()
        {
            var item = _collection?.Current;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            _held.RemoveAll(machine => machine == null);
            if (item == null || scene.name != item.Scene || _live)
            {
                Release();
                return;
            }
            if (item.Anchored && item.Anchor == null) StartAnchor(item);
            if (item.HasArea) DrawWaitArea(item);
            foreach (var start in item.Starts)
            {
                var obj = GameObject.Find(start.Object);
                if (obj == null) continue;
                Mark(obj);
                foreach (var machine in obj.GetComponents<PlayMakerFSM>())
                {
                    // Only once it waits for its start: stopped before its first states, a boss is left where the
                    // scene placed it, visible and hurting, instead of tucked away as the game sets it to wait.
                    if (machine.FsmName != start.Fsm || !machine.enabled) continue;
                    if (!string.IsNullOrEmpty(start.FromState) && machine.ActiveStateName != start.FromState) continue;
                    machine.enabled = false;
                    _held.Add(machine);
                }
            }
        }

        // Leaving a room, the held machines are only forgotten: started again on the way out, a trigger the knight
        // stands in opens the fight in the frames before the room is gone. The room entered next brings its own.
        private void Release(bool resume = false)
        {
            if (resume) foreach (var machine in _held) if (machine != null) machine.enabled = true;
            _held.Clear();
            foreach (var area in _areas) if (area != null) Destroy(area);
            _areas.Clear();
            if (_waitArea != null) Destroy(_waitArea);
            _waitArea = null;
        }

        private GameObject _waitArea;

        // Drawn in translucent blue from just below the gates' base up to the chosen height, or high above the
        // arena when there is no limit, so the height can be set by eye against the platforms.
        private void DrawWaitArea(RetreatItem item)
        {
            // The same area the game's waiting gates are put around, so what is drawn is what blocks.
            var area = Sincroniza.Client.Barrier.WaitGate.Area(Settings(item));
            if (area == null) return;
            if (_waitArea == null)
            {
                _waitArea = new GameObject("Sincroniza Debug Waiting Area");
                var renderer = _waitArea.AddComponent<SpriteRenderer>();
                renderer.sprite = Square();
                renderer.color = new Color(0.25f, 0.5f, 1f, 0.22f);
                renderer.sortingOrder = 99;
            }
            var rect = area.Value;
            _waitArea.transform.position = new Vector3(rect.center.x, rect.center.y, -0.1f);
            _waitArea.transform.localScale = new Vector3(rect.width, rect.height, 1f);
        }

        // The area as the game will measure it: from the gates, or from the marked anchor where there are none.
        private static WaitGateSettings Settings(RetreatItem item) => new WaitGateSettings
        {
            Gates = new System.Collections.Generic.List<string>(item.Gates),
            Height = item.Height,
            Below = item.Below,
            Raise = item.Raise,
            WidenLeft = item.WidenLeft,
            WidenRight = item.WidenRight,
            Anchor = item.Anchor,
        };

        // An arena with no gates has its area marked where the knight stands, on the floor; a first mark starts it
        // a few steps wide so it can be seen and then fitted.
        private const float FirstHalfWidth = 4f;

        // An arena without gates starts with its area where the fight is woken: over the area that starts it, as wide
        // and as high as that area, or around the knight when the start has no area of its own.
        private void StartAnchor(RetreatItem item)
        {
            var hero = HeroController.instance;
            if (hero == null || !Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            foreach (var start in item.Starts)
            {
                var trigger = GameObject.Find(start.Object);
                var box = trigger == null ? null : trigger.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                var bounds = box.bounds;
                if (bounds.size.x <= 0f)
                {
                    var centre = (Vector2)trigger.transform.TransformPoint(box.offset);
                    var size = Vector2.Scale(box.size, trigger.transform.lossyScale);
                    bounds = new Bounds(centre, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1f));
                }
                item.Anchor = new ArenaSpot { X = bounds.center.x, Y = bounds.min.y };
                if (item.WidenLeft == 0f && item.WidenRight == 0f) item.WidenLeft = item.WidenRight = bounds.extents.x;
                if (item.Height < 0f) item.Restore(bounds.size.y);
                _note = $"Area of {item.FightId} started over its start area; fit it, or F10 to mark it where you stand.";
                return;
            }
            MarkAnchor(item, hero);
        }

        private void MarkAnchor(RetreatItem item, HeroController hero)
        {
            var feet = hero.GetComponent<Collider2D>()?.bounds.min.y ?? hero.transform.position.y;
            var first = item.Anchor == null;
            item.Anchor = new ArenaSpot { X = hero.transform.position.x, Y = feet };
            if (first && item.WidenLeft == 0f && item.WidenRight == 0f)
            {
                item.WidenLeft = FirstHalfWidth;
                item.WidenRight = FirstHalfWidth;
            }
            _note = $"Area of {item.FightId} anchored at {item.Anchor.X:0.0}, {item.Anchor.Y:0.0}.";
        }

        private static Sprite Square()
        {
            if (_square != null) return _square;
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return _square = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        private readonly System.Collections.Generic.List<GameObject> _areas = new System.Collections.Generic.List<GameObject>();
        private static Sprite _square;

        // The area that starts the fight, drawn in translucent green so the recording can begin just inside it.
        private void Mark(GameObject trigger)
        {
            if (_areas.Exists(area => area != null && area.transform.parent == trigger.transform)) return;
            foreach (var box in trigger.GetComponents<BoxCollider2D>())
            {
                var area = new GameObject("Sincroniza Debug Start Area");
                area.transform.SetParent(trigger.transform, false);
                area.transform.localPosition = new Vector3(box.offset.x, box.offset.y, -0.1f);
                area.transform.localScale = new Vector3(box.size.x, box.size.y, 1f);
                var renderer = area.AddComponent<SpriteRenderer>();
                renderer.sprite = Square();
                renderer.color = new Color(0.2f, 0.9f, 0.3f, 0.3f);
                renderer.sortingOrder = 100;
                _areas.Add(area);
            }
        }

        private static readonly System.Reflection.FieldInfo MoveInput =
            typeof(HeroController).GetField("move_input", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        // The direction the player holds, as the game read it this frame.
        private static float Held(HeroController hero)
        {
            var input = (float)MoveInput.GetValue(hero);
            return Mathf.Abs(input) < 0.1f ? 0f : Mathf.Sign(input);
        }

        // Shared with the ability battery, which records its courses the way a player's way out is recorded.
        internal static RetreatSample Sample(HeroController hero)
        {
            var position = hero.transform.position;
            var state = hero.cState;
            return new RetreatSample
            {
                X = position.x,
                Y = position.y,
                Grounded = state.onGround,
                FacingRight = state.facingRight,
                Jumping = state.jumping,
                Dashing = state.dashing,
                DoubleJumping = state.doubleJumping,
                WallJumping = state.wallJumping,
                WallSliding = state.wallSliding,
                Input = Held(hero),
                Time = UnityEngine.Time.time,
                JumpHeld = InputHandler.Instance != null && InputHandler.Instance.inputActions.jump.IsPressed,
            };
        }

        // Some arenas are far from every door of their room, with no natural way from the door to them; the knight
        // is put where the developer marked once it has come in, so each visit starts as near the arena as a player
        // walking in would be.
        private string _arrivedAt;

        private void Arrive(HeroController hero)
        {
            var item = _collection?.Current;
            var visit = $"{_travelledTo}|{_visit}";
            if (item == null || _live || _travelledTo == null || !_loaded || _arrivedAt == visit) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != item.Scene) return;
            if (!Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            _arrivedAt = visit;
            if (item.Arrival != null) Put(hero, item.Arrival.X, item.Arrival.Y);
        }


        private void KeepArrival(RetreatItem item, HeroController hero)
        {
            var position = hero.transform.position;
            item.Arrival = new ArenaSpot { X = position.x, Y = position.y };
            _note = $"Arrival of {item.FightId} kept at {position.x:0.0}, {position.y:0.0}.";
        }

        // For a first visit, before any arrival is marked: on the floor of the area that starts the fight, held
        // while recording, or between the gates when the start has no area of its own.
        private void ToArena(RetreatItem item, HeroController hero)
        {
            foreach (var start in item.Starts)
            {
                var trigger = GameObject.Find(start.Object);
                var box = trigger == null ? null : trigger.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                var centre = (Vector2)trigger.transform.TransformPoint(box.offset);
                var size = Vector2.Scale(box.size, trigger.transform.lossyScale);
                // The middle of the area: a knight put at its foot can land under the floor and fall out of the room.
                Put(hero, centre.x, centre.y);
                Modding.Logger.Log($"[Sincroniza Debug] Start area of {item.FightId}: {start.Object} at {centre.x:0.0}, {centre.y:0.0}, size {Mathf.Abs(size.x):0.0} x {Mathf.Abs(size.y):0.0}, enabled {box.enabled}, active {trigger.activeInHierarchy}.");
                _note = $"Brought to where {item.FightId} starts. F8 keeps this spot as the arrival.";
                return;
            }
            var span = Sincroniza.Client.Barrier.WaitGate.Span(Settings(item));
            if (span == null) return;
            Put(hero, span.Value.center.x, span.Value.yMin + item.Raise + 1f);
        }

        // A press acts at once; held, it repeats after a short pause, steadily, as text keys do.
        private const float RepeatDelay = 0.35f, RepeatEvery = 0.06f;
        private readonly System.Collections.Generic.Dictionary<string, float[]> _holds = new System.Collections.Generic.Dictionary<string, float[]>();

        private bool Repeats(KeyCode key) => Held(Input.GetKey(key), key.ToString());

        // A repeat button reports some GUI passes as up even while held, so a press only ends after a real gap.
        private bool Held(bool down, string name)
        {
            if (!down) return false;
            var now = Time.unscaledTime;
            // When the press began, when it was last seen down, and when it last stepped.
            if (!_holds.TryGetValue(name, out var hold) || now - hold[1] > 0.15f)
            {
                _holds[name] = new[] { now, now, now };
                return true;
            }
            hold[1] = now;
            if (now - hold[0] < RepeatDelay || now - hold[2] < RepeatEvery) return false;
            hold[2] = now;
            return true;
        }

        private static void Put(HeroController hero, float x, float y)
        {
            hero.transform.position = new Vector3(x, y, hero.transform.position.z);
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
        }

        // One file per arena holds everything the editor changes in it, written whole as soon as anything changes:
        // the mode, the area, each way out and the arrival. Opening the editor reads those files and nothing else
        // over the fight's own data, so what was on screen when the game closed is what comes back.
        private static string ArenaFolder => Path.Combine(Folder, "arenas");
        private static string ArenaFile(string fightId) => Path.Combine(ArenaFolder, fightId + ".json");
        private static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
        };
        private readonly System.Collections.Generic.Dictionary<string, string> _written = new System.Collections.Generic.Dictionary<string, string>();

        private void Persist(RetreatItem item)
        {
            // The following copy only mirrors the leading one, which writes the same folder; a recording under way
            // is saved when it ends.
            if (item == null || !item.HasArea || Following || _collection.Recording != null) return;
            var text = JsonConvert.SerializeObject(_collection.Snapshot(item), Json);
            if (_written.TryGetValue(item.FightId, out var last) && last == text) return;
            try
            {
                Directory.CreateDirectory(ArenaFolder);
                File.WriteAllText(ArenaFile(item.FightId), text);
                _written[item.FightId] = text;
            }
            catch (Exception error)
            {
                _note = $"Could not save {item.FightId}: {error.GetType().Name}.";
                Modding.Logger.LogError($"[Sincroniza Debug] {item.FightId} was not saved: {error}");
            }
        }

        private void Reload()
        {
            _written.Clear();
            foreach (var item in _collection.Items)
            {
                var file = ArenaFile(item.FightId);
                if (!File.Exists(file)) continue;
                try
                {
                    _collection.Load(JsonConvert.DeserializeObject<ArenaRecord>(File.ReadAllText(file), Json));
                    _written[item.FightId] = JsonConvert.SerializeObject(_collection.Snapshot(item), Json);
                }
                catch (Exception error)
                {
                    _note = $"Could not read {item.FightId}; its fight data is shown.";
                    Modding.Logger.LogError($"[Sincroniza Debug] Could not read {file}: {error}");
                }
            }
        }

        private void Save(HeroController hero)
        {
            var item = _collection.Current;
            // Nothing sampled means the recording failed, not that the knight stood still: the first frame is
            // always kept. Saving it would leave a way out that only puts the knight back where it began.
            if (_collection.Recording.Points.Count == 0)
            {
                _collection.Restart();
                _note = "Nothing was recorded; see the mod log. Record it again.";
                Modding.Logger.LogError($"[Sincroniza Debug] The way out of {item.FightId} had no points; not saved.");
                return;
            }
            var position = hero.transform.position;
            var path = _collection.Finish(position.x, position.y, hero.cState.onGround);
            Modding.Logger.Log($"[Sincroniza Debug] Way out of {item.FightId} recorded: {path.Count} points.");
            _note = $"Saved the {SideName(_collection.Side)} of {item.FightId}: {path.Count} points.";
        }

        private static Text Label(Transform parent)
        {
            var canvasObject = new GameObject("Label");
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1001;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var rect = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = new Vector2(0.04f, 0.74f);
            rect.anchorMax = new Vector2(0.96f, 0.96f);
            rect.sizeDelta = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 32;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, 0.58f, 0.18f);
            text.raycastTarget = false;
            text.enabled = false;
            rect.gameObject.AddComponent<Outline>().effectColor = Color.black;
            return text;
        }

        internal sealed class ModLog : ILog
        {
            public void Debug(string message) { }
            public void Info(string message) { }
            public void Warn(string message) => Modding.Logger.LogWarn("[Sincroniza Debug] " + message);
            public void Error(string message) => Modding.Logger.LogError("[Sincroniza Debug] " + message);
        }
    }
}
