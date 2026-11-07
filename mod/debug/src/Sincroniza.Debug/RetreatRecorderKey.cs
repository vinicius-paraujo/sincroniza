using System;
using System.IO;
using System.Linq;
using Modding;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug {
    /// <summary>
    /// Records the ways out of the arenas as the developer walks them, for the knights that give up waiting to
    /// follow. F3 opens a panel listing every fight with a wait gate and what is kept for it, where a fight is
    /// chosen, given one way out or one for each side, previewed, played as in normal play or recorded again;
    /// closed, the game plays as usual under a line saying what is being collected. F7 starts and stops a
    /// recording without opening the panel, so a way out is walked in one go.
    /// </summary>
    public sealed class RetreatRecorderKey : MonoBehaviour {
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

        public static void Install() {
            var obj = new GameObject("Sincroniza Debug Retreat Recorder");
            DontDestroyOnLoad(obj);
            _instance = obj.AddComponent<RetreatRecorderKey>();
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) => _instance._loaded = true;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => _instance.Forget(scene.name);
            // Leaving a room writes its state, and some rooms read it while they load, before the load is reported;
            // the room travelled to is forgotten right after the one left is written.
            On.GameManager.SaveLevelState += (orig, game) => {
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
        /// Shows the collection without waiting for the first press, for a recording run. With a plan, only its
        /// fights are collected, in its order, and the knight is brought to each arena in turn.
        /// </summary>
        public static void Open(string plan = null, string copy = null, string role = null, bool playNormally = false) {
            _instance._closed = false;
            _instance._playNormally = playNormally;
            _instance._plan = plan;
            _instance._copy = copy;
            _instance._link = role == "lead" ? RecorderLink.Lead() : role == "follow" ? RecorderLink.Follow() : null;
            _instance.OpenCollection();
        }

        // With two copies of the game, one leads and the other follows it to the same arena and the same mode, so
        // both knights are always in the same room under the same rules: a fight starts only when every knight can
        // reach it, and the room is run by whichever copy entered it first.
        private RecorderLink _link;
        private bool Following => _link != null && _link.Follows;

        private string _plan;
        private string _travelledTo;

        // Named in each saved file when two copies of the game record at once, so their recordings are told apart.
        private string _copy;

        private readonly Sincroniza.Client.Barrier.WaitRetreat _preview = new Sincroniza.Client.Barrier.WaitRetreat();
        // The room entered as in normal play: the fight is not held, nothing is drawn and the knight can be hurt,
        // with the boss alive as on a first visit.
        private bool _live;
        private bool _wasInvincible;

        /// <summary>True once a collection was opened and then closed after its last way out.</summary>
        public static bool Closed => _instance._closed;

        private void OpenCollection() {
            if (_collection != null) return;
            var catalog = EmbeddedBossLoader.Load(new ModLog());
            _collection = string.IsNullOrEmpty(_plan)
                ? RetreatCollection.For(catalog)
                : RetreatCollection.For(catalog, JsonConvert.DeserializeObject<System.Collections.Generic.List<RetreatPlanEntry>>(File.ReadAllText(_plan)));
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

        private void Close() {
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
        private void Guard() {
            if (_collection == null || _live || PlayerData.instance.GetBool("isInvincible")) return;
            Modding.Logger.Log($"[Sincroniza Debug] The knight was found vulnerable in {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}; made invincible again.");
            PlayerData.instance.SetBool("isInvincible", true);
        }

        private static string Folder => Path.Combine(Application.persistentDataPath, "Sincroniza Recordings");

        private void Update() {
            var hero = HeroController.instance;
            if (hero == null) {
                _text.enabled = false;
                return;
            }

            if (_collection == null) {
                // Nothing shows until the first press, so normal debug runs are not covered by the overlay.
                if (!Input.GetKeyDown(PanelKey)) return;
                OpenCollection();
                if (_collection == null) return;
                Panel(true, hero);
            }
            else if (Following) {
                Follow();
                LeaveFor();
            }
            else {
                Keys(hero);
                Arrive(hero);
                PlayNormallyOnArrival(hero);
                if (_link != null) Tell();
            }

            Guard();
            Travel();
            Hold();
            Watch(hero);
            KeepArea(_collection?.Current);
            if (_collection?.Recording != null) _collection.Recording.Sample(Sample(hero));
            _text.enabled = _collection != null;
            if (_collection != null) _text.text = Screen();
        }

        private void Keys(HeroController hero) {
            if (Input.GetKeyDown(PanelKey)) Panel(!_panel, hero);
            // The base is moved with the room in view, where the drawn area shows where the arena really is.
            var item = _collection?.Current;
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
            if (!Input.GetKeyDown(Record) || _live || _preview.Active || _collection.Done) return;
            if (_collection.Recording != null) Save(hero);
            else {
                Panel(false, hero);
                _collection.Begin();
                _note = "";
            }
        }

        private void Panel(bool open, HeroController hero) {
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

        private static void ShowCursor() {
            Cursor.visible = true;
        }

        private void OnDestroy() {
            ModHooks.CursorHook -= ShowCursor;
        }

        // Plays the kept way out as a knight giving up would walk it: put back where the recording began, with no
        // control, following the recording to its end.
        private void StartPreview(HeroController hero) {
            var item = _collection.Current;
            var path = _collection.Kept;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (item == null || path == null || path.Count == 0 || scene != item.Scene) return;
            var start = path[0];
            hero.transform.position = new Vector3(start.X, start.Y, hero.transform.position.z);
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
            var gates = new System.Collections.Generic.List<string>(item.Gates);
            var gate = new WaitGateSettings { Path = path, Gates = gates, Height = item.Height, Below = item.Below, Raise = item.Raise, WidenLeft = item.WidenLeft, WidenRight = item.WidenRight };
            var span = Sincroniza.Client.Barrier.WaitGate.Span(gates);
            System.Func<Vector2, bool> inside = position => span != null
                && WaitArea.Contains(span.Value.xMin, span.Value.xMax, span.Value.yMin, item.Height, position.x, position.y, item.Below, item.Raise, item.WidenLeft, item.WidenRight);
            _note = _preview.Begin(gate, inside) ? "" : "The preview could not start.";
        }

        // Enters the room anew through the plan's door, which resets it and the boss as on a first visit: in normal
        // play to see how it behaves, or back to recording.
        // A scripted run presses "Play normally" once the first arena is reached, as a player would after
        // recording, so the reload into normal play can be reproduced without the panel.
        private bool _playNormally;

        private void PlayNormallyOnArrival(HeroController hero) {
            if (!_playNormally || _travelledTo == null || !_loaded || !Steps.Game.InControl) return;
            if (GameManager.instance.IsInSceneTransition || _untold != null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _collection.Current?.Scene) return;
            _playNormally = false;
            ApplyKept(_collection.Current);
            Panel(false, hero);
            Enter(true);
        }

        private void Enter(bool live) {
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

        private void Tell() {
            if (_untold == null || !_loaded || !Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _collection?.Current?.Scene) return;
            _link.Share(_untold);
            _untold = null;
        }

        // Somewhere no arena of the plan is, to wait while the leading copy enters on its own.
        private const string Aside = "Town";
        private const string AsideDoor = "left1";
        private RecorderLink.State _leaving;

        // Steps out of the arena the leading copy is about to enter, and says so once outside.
        private void LeaveFor() {
            if (_leaving == null || !Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene == _leaving.Scene) {
                Release();
                Go(Aside, AsideDoor);
                return;
            }
            _link.Report(_leaving.Visit, scene);
            _leaving = null;
        }

        // Goes wherever the leading copy last went, in the mode it went there in.
        private void Follow() {
            var state = _link.Next();
            if (state == null) return;
            if (state.Done) {
                Close();
                return;
            }
            if (state.Leave) {
                _leaving = state;
                return;
            }
            _collection.Seek(state.Index);
            if (state.Live) Apply(state.FightId, state.Path, state.LeftPath, state.RightPath, state.Height, state.Fork, state.Raise, state.WidenLeft, state.WidenRight);
            Enter(state.Live);
        }

        // Normal play reads the fights the mod carries, which know nothing yet of the way out just recorded; a
        // knight giving up there would be walked straight at the door instead. The kept one is put in their place
        // for the rest of the session.
        private static void Apply(string fightId, System.Collections.Generic.List<RetreatPoint> path,
            System.Collections.Generic.List<RetreatPoint> left, System.Collections.Generic.List<RetreatPoint> right, float height, bool fork, float raise, float widenLeft, float widenRight) {
            var client = Steps.BarrierProbe.Client;
            if (client == null) return;
            var starts = Modding.ReflectionHelper.GetField<Sincroniza.Client.Barrier.BarrierClient, Sincroniza.Client.Barrier.FightStarts>(client, "_starts");
            var gate = starts?.Fight(fightId)?.WaitGate;
            if (gate == null) return;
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

        private void StopPreview() {
            if (!_preview.Active) return;
            _preview.Finish();
            _note = "Preview stopped.";
        }

        private void Watch(HeroController hero) {
            if (_preview.Active && _preview.Tick()) _note = "Preview ended.";
        }

        private static string SideName(RetreatSide side) =>
            side == RetreatSide.Left ? "left way out" : side == RetreatSide.Right ? "right way out" : "way out";

        // The line kept on screen with the panel closed.
        private string Screen() {
            if (_collection.Done) return $"Every way out is recorded, in {Folder}. {Record}: close.";
            var item = _collection.Current;
            var side = SideName(_collection.Side);
            if (Following) return $"{item.FightId}: following the other copy ({(_live ? "normal play" : "recording")}).";
            var note = _note.Length > 0 ? $"  {_note}" : "";
            if (_live) return $"{item.FightId}: normal play, the fight not held. {PanelKey}: panel{note}";
            if (_preview.Active) return $"{item.FightId}: previewing the {side}. {PanelKey}: panel{note}";
            if (_collection.Recording != null) {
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

        private static GUIStyle Style(Color color, int size = 9) {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = false, padding = new RectOffset(2, 2, 1, 1) };
            style.normal.textColor = color;
            return style;
        }

        private void Styles() {
            if (_box != null) return;
            _box = new GUIStyle(GUI.skin.box);
            _box.normal.background = Fill(new Color(0.08f, 0.06f, 0.05f, 0.94f));
            _label = Style(Light);
            _dim = Style(Dim);
            _ok = Style(Ok);
            _pending = Style(Amber);
            _head = Style(Amber, 10);
            _head.fontStyle = FontStyle.Bold;
            _button = new GUIStyle(GUI.skin.button) { fontSize = 9, padding = new RectOffset(5, 5, 2, 2) };
            _button.normal.background = Fill(new Color(0.16f, 0.13f, 0.09f));
            _button.hover.background = Fill(new Color(0.27f, 0.21f, 0.14f));
            _button.normal.textColor = _button.hover.textColor = Light;
            _chosen = new GUIStyle(_button);
            _chosen.normal.background = _chosen.hover.background = Fill(new Color(0.23f, 0.18f, 0.13f));
            _chosen.normal.textColor = _chosen.hover.textColor = Amber;
        }

        private static Texture2D Fill(Color color) {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private void OnGUI() {
            if (!_panel || _collection == null || Following) return;
            var hero = HeroController.instance;
            if (hero == null) return;
            Styles();
            var scale = Mathf.Min(UnityEngine.Screen.width / LayoutWidth, UnityEngine.Screen.height / LayoutHeight);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(0, 0, LayoutWidth, LayoutHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var area = new Rect(20, 16, LayoutWidth - 40, LayoutHeight - 32);
            GUI.Box(area, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(area.x + 4, area.y + 4, area.width - 8, area.height - 8));
            GUILayout.BeginHorizontal();
            FightList(area.width * 0.44f, area.height - 8);
            FightDetail(hero, area.height - 8);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void FightList(float width, float height) {
            GUILayout.BeginVertical(GUILayout.Width(width), GUILayout.Height(height));
            var items = _collection.Items;
            var ready = items.Count(item => item.Sides.All(side => _collection.KeptFor(item, side) != null));
            GUILayout.Label($"Fights with a wait: {ready} of {items.Count} ready", _head);
            _scroll = GUILayout.BeginScrollView(_scroll);
            for (var i = 0; i < items.Count; i++) {
                var item = items[i];
                var chosen = i == _collection.Index;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(item.FightId, chosen ? _chosen : _button, GUILayout.Width(width * 0.6f))) Pick(i);
                GUILayout.FlexibleSpace();
                foreach (var side in item.Sides) {
                    var kept = _collection.KeptFor(item, side) != null;
                    var name = side == RetreatSide.Left ? "left" : side == RetreatSide.Right ? "right" : kept ? "single" : "missing";
                    GUILayout.Label(name, kept ? _ok : _pending);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void FightDetail(HeroController hero, float height) {
            GUILayout.BeginVertical(GUILayout.Height(height));
            if (_collection.Done) {
                GUILayout.Label("Every way out is kept.", _head);
                if (GUILayout.Button("Close the collection", _button)) {
                    Panel(false, hero);
                    Close();
                }
                GUILayout.EndVertical();
                return;
            }
            var item = _collection.Current;
            GUILayout.Label($"{item.FightId} - {item.Scene}", _head);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mode", _dim, GUILayout.Width(56));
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
            GUILayout.Label("Area", _dim, GUILayout.Width(56));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(20)), "h-")) item.Adjust(-1);
            GUILayout.Label(item.Height < 0f ? "no height limit" : $"height {item.Height:0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(20)), "h+")) item.Adjust(1);
            GUILayout.Label("(num -/+)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("", _dim, GUILayout.Width(56));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(20)), "b-")) item.Lift(-1);
            GUILayout.Label($"base +{item.Raise:0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(20)), "b+")) item.Lift(1);
            GUILayout.Label("(PgDn/PgUp)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            // The left edge on the left of the row and the right edge on the right, each moved outwards by "+".
            GUILayout.BeginHorizontal();
            GUILayout.Label("", _dim, GUILayout.Width(56));
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(20)), "l-")) item.SpreadLeft(-1);
            GUILayout.Label($"left edge {item.WidenLeft:+0.0;-0.0;0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(20)), "l+")) item.SpreadLeft(1);
            GUILayout.Label("(Del/Ins)", _dim);
            GUILayout.FlexibleSpace();
            if (Held(GUILayout.RepeatButton("-", _button, GUILayout.Width(20)), "r-")) item.SpreadRight(-1);
            GUILayout.Label($"right edge {item.WidenRight:+0.0;-0.0;0.0}", _label);
            if (Held(GUILayout.RepeatButton("+", _button, GUILayout.Width(20)), "r+")) item.SpreadRight(1);
            GUILayout.Label("(Home/End)", _dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Room", _dim, GUILayout.Width(56));
            if (item.Door.Length > 0 && GUILayout.Button("Go to the fight", _button)) {
                StopPreview();
                _travelledTo = null;
            }
            if (_live) {
                if (GUILayout.Button("Back to recording", _chosen)) Enter(false);
            }
            else if (item.Sides.Any(side => _collection.KeptFor(item, side) != null)) {
                if (GUILayout.Button("Play normally", _button)) {
                    StopPreview();
                    ApplyKept(item);
                    Panel(false, hero);
                    Enter(true);
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            if (_note.Length > 0) GUILayout.Label(_note, _pending);
            GUILayout.Label($"{PanelKey}: close the panel - {Record}: start and stop recording" + (_link != null ? " - this copy leads" : ""), _dim);
            GUILayout.EndVertical();
        }

        private void Exit(HeroController hero, RetreatItem item, RetreatSide side) {
            var kept = _collection.KeptFor(item, side);
            GUILayout.BeginHorizontal();
            var name = side == RetreatSide.Left ? "Left" : side == RetreatSide.Right ? "Right" : "Way out";
            GUILayout.Label(name, _dim, GUILayout.Width(56));
            GUILayout.Label(kept != null ? $"kept, {kept.Count} points" : "missing", kept != null ? _ok : _pending, GUILayout.Width(96));
            if (kept != null && GUILayout.Button("Preview", _button)) {
                StopPreview();
                _collection.Choose(side);
                StartPreview(hero);
                if (_preview.Active) Panel(false, hero);
            }
            if (!_live && GUILayout.Button(kept != null ? "Record again" : "Record", kept != null ? _button : _chosen)) {
                StopPreview();
                _collection.Choose(side);
                _collection.Restart();
                _note = $"Stand deep in the arena, where a knight waits, and press {Record}.";
                Panel(false, hero);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void Pick(int index) {
            if (index == _collection.Index) return;
            StopPreview();
            if (_live) Enter(false);
            _collection.Seek(index);
            _note = "";
        }

        private void Sided(bool twoSided) {
            StopPreview();
            _collection.SetTwoSided(twoSided);
            _note = twoSided ? "Record a way out for each side the arena is reached from." : "";
        }

        private void Forked() {
            StopPreview();
            _collection.SetFork();
            _note = "Record a way out from each half of the room: left half and right half.";
        }

        // The ways out kept for an arena, as normal play will read them.
        private void ApplyKept(RetreatItem item) => Apply(item.FightId, Kept(item, RetreatSide.Single),
            Kept(item, RetreatSide.Left), Kept(item, RetreatSide.Right), item.Height, item.Fork, item.Raise, item.WidenLeft, item.WidenRight);

        private System.Collections.Generic.List<RetreatPoint> Kept(RetreatItem item, RetreatSide side) =>
            item.Sides.Contains(side) ? _collection.KeptFor(item, side) : null;

        // Brings the knight to the current arena once per way out, through the plan's door, with the room and the
        // boss as a player first meets them. Going back to the previous way out brings it there again.
        private void Travel() {
            var item = _collection?.Current;
            if (item == null || item.Door.Length == 0) return;
            var key = $"{_collection.Index}|{item.FightId}";
            if (_travelledTo == key) return;
            if (!Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            if (!FollowerOut(key, item)) return;
            _travelledTo = key;
            foreach (var field in item.FalseFields) PlayerData.instance.SetBool(field, false);
            _forgetting = item;
            // The copy that runs the server also clears what the session's shared save holds of the room.
            if (_link == null || !_link.Follows) {
                try {
                    Steps.SharedSave.Forget(new[] { item.Scene, item.Scene + "_boss" }, item.FalseFields, new System.Collections.Generic.Dictionary<string, int>());
                }
                catch (System.Exception error) {
                    Modding.Logger.LogWarn($"[Sincroniza Debug] The shared save kept {item.Scene}: {error.GetType().Name}");
                }
            }
            Release();
            _visit++;
            _loaded = false;
            if (_link != null && !_link.Follows)
                _untold = (new RecorderLink.State {
                    Index = _collection.Index, FightId = item.FightId, Live = _live, Visit = _visit,
                    Path = _live ? Kept(item, RetreatSide.Single) : null, Height = item.Height,
                    LeftPath = _live ? Kept(item, RetreatSide.Left) : null, RightPath = _live ? Kept(item, RetreatSide.Right) : null,
                    Fork = item.Fork, Raise = item.Raise, WidenLeft = item.WidenLeft, WidenRight = item.WidenRight,
                });
            Go(item.Scene, item.Door);
        }

        // The room is forgotten once its new copy is loaded and before its objects read what was stored: the
        // game writes a room's state as it leaves it, so a fight won there would come back as already won.
        private RetreatItem _forgetting;

        private void Forget(string loaded) {
            if (_forgetting == null || !Forgotten(loaded)) return;
            ForgetRoom(_forgetting);
            StartCoroutine(Unset(loaded));
        }

        // Some arenas still come in marked as done, from wherever their state is kept. Their objects read it as
        // they start, and their machines look at it only a frame later; cleared in between, the room behaves as
        // on a first visit, whatever kept it.
        private System.Collections.IEnumerator Unset(string loaded) {
            // A few frames: a lever that comes in pulled tells the arena it is done a frame after it starts, and a
            // machine that already took the done branch is started over.
            for (var frame = 0; frame < 4; frame++) {
                yield return null;
                foreach (var item in FindObjectsOfType<PersistentBoolItem>()) {
                    if (item.gameObject.scene.name != loaded) continue;
                    if (item.persistentBoolData != null) item.persistentBoolData.activated = false;
                    foreach (var machine in item.GetComponents<PlayMakerFSM>()) {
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
        private static void ForgetRoom(RetreatItem item) {
            var data = SceneData.instance;
            if (data == null) return;
            bool Arena(string scene) => scene == item.Scene || scene == item.Scene + "_boss";
            data.persistentBoolItems.RemoveAll(entry => Arena(entry.sceneName));
            data.persistentIntItems.RemoveAll(entry => Arena(entry.sceneName));
            data.geoRocks.RemoveAll(entry => Arena(entry.sceneName));
        }

        private static void Go(string scene, string door) => GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo {
            SceneName = scene, EntryGateName = door, EntryDelay = 0f,
            WaitForSceneTransitionCameraFade = true, Visualization = GameManager.SceneLoadVisualizations.Default,
        });

        // A following copy that does not answer, such as one that was closed, must not keep this one waiting.
        private const float LeaveLimit = 30f;
        private string _askedFor;
        private float _askedAt;

        // Asks the following copy out of the arena and holds the journey until it is outside.
        private bool FollowerOut(string key, RetreatItem item) {
            if (_link == null || _link.Follows) return true;
            if (_askedFor != key) {
                _askedFor = key;
                _askedAt = Time.unscaledTime;
                _visit++;
                _link.Share(new RecorderLink.State { Index = _collection.Index, FightId = item.FightId, Visit = _visit, Leave = true, Scene = item.Scene });
                _note = "Waiting for the other copy to leave the room...";
                return false;
            }
            if (_link.Left(_visit, item.Scene) || Time.unscaledTime - _askedAt > LeaveLimit) {
                _askedFor = null;
                _note = "";
                return true;
            }
            return false;
        }

        private readonly System.Collections.Generic.List<PlayMakerFSM> _held = new System.Collections.Generic.List<PlayMakerFSM>();

        // The boss stays alive, as when a player first walks in, but its fight must not begin while the way
        // out is walked; a machine that is not running never hears the arena's trigger.
        private void Hold() {
            var item = _collection?.Current;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            _held.RemoveAll(machine => machine == null);
            if (item == null || scene.name != item.Scene || _live) {
                Release();
                return;
            }
            DrawWaitArea(item);
            foreach (var start in item.Starts) {
                var obj = GameObject.Find(start.Object);
                if (obj == null) continue;
                Mark(obj);
                foreach (var machine in obj.GetComponents<PlayMakerFSM>()) {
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
        private void Release(bool resume = false) {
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
        private void DrawWaitArea(RetreatItem item) {
            // The same area the game's waiting gates are put around, so what is drawn is what blocks.
            var area = Sincroniza.Client.Barrier.WaitGate.Area(new WaitGateSettings {
                Gates = new System.Collections.Generic.List<string>(item.Gates), Height = item.Height, Below = item.Below,
                Raise = item.Raise, WidenLeft = item.WidenLeft, WidenRight = item.WidenRight,
            });
            if (area == null) return;
            if (_waitArea == null) {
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

        private static Sprite Square() {
            if (_square != null) return _square;
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return _square = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        private readonly System.Collections.Generic.List<GameObject> _areas = new System.Collections.Generic.List<GameObject>();
        private static Sprite _square;

        // The area that starts the fight, drawn in translucent green so the recording can begin just inside it.
        private void Mark(GameObject trigger) {
            if (_areas.Exists(area => area != null && area.transform.parent == trigger.transform)) return;
            foreach (var box in trigger.GetComponents<BoxCollider2D>()) {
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
        private static float Held(HeroController hero) {
            var input = (float) MoveInput.GetValue(hero);
            return Mathf.Abs(input) < 0.1f ? 0f : Mathf.Sign(input);
        }

        // Shared with the ability battery, which records its courses the way a player's way out is recorded.
        internal static RetreatSample Sample(HeroController hero) {
            var position = hero.transform.position;
            var state = hero.cState;
            return new RetreatSample {
                X = position.x, Y = position.y, Grounded = state.onGround, FacingRight = state.facingRight,
                Jumping = state.jumping, Dashing = state.dashing, DoubleJumping = state.doubleJumping,
                WallJumping = state.wallJumping, WallSliding = state.wallSliding, Input = Held(hero), Time = UnityEngine.Time.time,
                JumpHeld = InputHandler.Instance != null && InputHandler.Instance.inputActions.jump.IsPressed,
            };
        }

        // Some arenas are far from every door of their room, with no natural way from the door to them; the knight
        // is put where the developer marked once it has come in, so each visit starts as near the arena as a player
        // walking in would be.
        private string _arrivedAt;

        private static string ArrivalFile(RetreatItem item) => Path.Combine(Folder, "arrival", item.FightId + ".json");

        private void Arrive(HeroController hero) {
            var item = _collection?.Current;
            var visit = $"{_travelledTo}|{_visit}";
            if (item == null || _live || _travelledTo == null || !_loaded || _arrivedAt == visit) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != item.Scene) return;
            if (!Steps.Game.InControl || GameManager.instance.IsInSceneTransition) return;
            _arrivedAt = visit;
            var file = ArrivalFile(item);
            if (!File.Exists(file)) return;
            try {
                var spot = JsonConvert.DeserializeObject<Vector2Data>(File.ReadAllText(file));
                Put(hero, spot.X, spot.Y);
            }
            catch (Exception error) {
                Modding.Logger.LogWarn($"[Sincroniza Debug] Arrival of {item.FightId} unread: {error.GetType().Name}");
            }
        }

        private void KeepArrival(RetreatItem item, HeroController hero) {
            var position = hero.transform.position;
            Directory.CreateDirectory(Path.GetDirectoryName(ArrivalFile(item)));
            File.WriteAllText(ArrivalFile(item), JsonConvert.SerializeObject(new Vector2Data { X = position.x, Y = position.y }));
            _note = $"Arrival of {item.FightId} kept at {position.x:0.0}, {position.y:0.0}.";
        }

        // For a first visit, before any arrival is marked: on the floor of the area that starts the fight, held
        // while recording, or between the gates when the start has no area of its own.
        private void ToArena(RetreatItem item, HeroController hero) {
            foreach (var start in item.Starts) {
                var trigger = GameObject.Find(start.Object);
                var box = trigger == null ? null : trigger.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                var centre = (Vector2) trigger.transform.TransformPoint(box.offset);
                var size = Vector2.Scale(box.size, trigger.transform.lossyScale);
                // The middle of the area: a knight put at its foot can land under the floor and fall out of the room.
                Put(hero, centre.x, centre.y);
                Modding.Logger.Log($"[Sincroniza Debug] Start area of {item.FightId}: {start.Object} at {centre.x:0.0}, {centre.y:0.0}, size {Mathf.Abs(size.x):0.0} x {Mathf.Abs(size.y):0.0}, enabled {box.enabled}, active {trigger.activeInHierarchy}.");
                _note = $"Brought to where {item.FightId} starts. F8 keeps this spot as the arrival.";
                return;
            }
            var span = Sincroniza.Client.Barrier.WaitGate.Span(new System.Collections.Generic.List<string>(item.Gates));
            if (span == null) return;
            Put(hero, span.Value.center.x, span.Value.yMin + item.Raise + 1f);
        }

        // A press acts at once; held, it repeats after a short pause, steadily, as text keys do.
        private const float RepeatDelay = 0.35f, RepeatEvery = 0.06f;
        private readonly System.Collections.Generic.Dictionary<string, float[]> _holds = new System.Collections.Generic.Dictionary<string, float[]>();

        private bool Repeats(KeyCode key) => Held(Input.GetKey(key), key.ToString());

        // A repeat button reports some GUI passes as up even while held, so a press only ends after a real gap.
        private bool Held(bool down, string name) {
            if (!down) return false;
            var now = Time.unscaledTime;
            // When the press began, when it was last seen down, and when it last stepped.
            if (!_holds.TryGetValue(name, out var hold) || now - hold[1] > 0.15f) {
                _holds[name] = new[] { now, now, now };
                return true;
            }
            hold[1] = now;
            if (now - hold[0] < RepeatDelay || now - hold[2] < RepeatEvery) return false;
            hold[2] = now;
            return true;
        }

        private static void Put(HeroController hero, float x, float y) {
            hero.transform.position = new Vector3(x, y, hero.transform.position.z);
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
        }

        private sealed class Vector2Data {
            public float X { get; set; }
            public float Y { get; set; }
        }

        // The area's limits are kept the moment they change, apart from the ways out: set without recording a new
        // way out, they would otherwise be lost when the game closes.
        private static string AreaFile(string fightId) => Path.Combine(Folder, "area", fightId + ".json");
        private string _keptArea;

        private void KeepArea(RetreatItem item) {
            if (item == null) return;
            var area = new SavedArea { Height = item.Height, Raise = item.Raise, WidenLeft = item.WidenLeft, WidenRight = item.WidenRight };
            var text = JsonConvert.SerializeObject(area);
            var key = item.FightId + text;
            if (_keptArea == null) { _keptArea = key; return; }
            if (_keptArea == key) return;
            var first = !_keptArea.StartsWith(item.FightId + "{");
            _keptArea = key;
            // Arriving at another arena is not a change to keep.
            if (first) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(AreaFile(item.FightId)));
                File.WriteAllText(AreaFile(item.FightId), text);
            }
            catch (Exception error) {
                Modding.Logger.LogWarn($"[Sincroniza Debug] The area of {item.FightId} was not kept: {error.GetType().Name}");
            }
        }

        // Read after the ways out, so limits set later than the last recording win.
        private void ReloadAreas() {
            var folder = Path.Combine(Folder, "area");
            if (!Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder, "*.json")) {
                var item = _collection.Find(Path.GetFileNameWithoutExtension(file));
                if (item == null) continue;
                try {
                    var area = JsonConvert.DeserializeObject<SavedArea>(File.ReadAllText(file));
                    item.Restore(area.Height);
                    item.Raise = Mathf.Max(0f, area.Raise);
                    item.WidenLeft = area.WidenLeft;
                    item.WidenRight = area.WidenRight;
                    Modding.Logger.Log($"[Sincroniza Debug] Area of {item.FightId}: height {item.Height}, base +{item.Raise}, left {item.WidenLeft}, right {item.WidenRight}.");
                }
                catch (Exception error) {
                    Modding.Logger.LogWarn($"[Sincroniza Debug] Skipped the area in {Path.GetFileName(file)}: {error.GetType().Name}");
                }
            }
        }

        private sealed class SavedArea {
            public float Height { get; set; } = -1f;
            public float Raise { get; set; }
            public float WidenLeft { get; set; }
            public float WidenRight { get; set; }
        }

        // Every recording is a file of its own, named with the moment it was made; the newest of each arena and
        // side is the one in play, so a session goes on from where the last one stopped.
        private void Reload() {
            if (!Directory.Exists(Folder)) return;
            var restored = 0;
            foreach (var file in Directory.GetFiles(Folder, "*.json").OrderBy(File.GetLastWriteTimeUtc)) {
                SavedWayOut saved;
                try { saved = JsonConvert.DeserializeObject<SavedWayOut>(File.ReadAllText(file)); }
                catch (Exception error) {
                    Modding.Logger.LogWarn($"[Sincroniza Debug] Skipped {Path.GetFileName(file)}: {error.GetType().Name}");
                    continue;
                }
                if (saved?.FightId == null || saved.Path == null || saved.Path.Count == 0) continue;
                var side = saved.Side == "left" ? RetreatSide.Left : saved.Side == "right" ? RetreatSide.Right : RetreatSide.Single;
                _collection.Restore(saved.FightId, side, saved.Path, saved.Height, saved.Fork, saved.Raise, saved.WidenLeft, saved.WidenRight);
                restored++;
            }
            Modding.Logger.Log($"[Sincroniza Debug] Restored {restored} saved way(s) out from {Folder}.");
            ReloadAreas();
        }

        private sealed class SavedWayOut {
            public string FightId { get; set; }
            public string Side { get; set; }
            public float Height { get; set; } = -1f;
            public bool Fork { get; set; }
            public float Raise { get; set; }
            public float WidenLeft { get; set; }
            public float WidenRight { get; set; }
            public System.Collections.Generic.List<RetreatPoint> Path { get; set; }
        }

        private void Save(HeroController hero) {
            var item = _collection.Current;
            // Nothing sampled means the recording failed, not that the knight stood still: the first frame is
            // always kept. Saving it would leave a way out that only puts the knight back where it began.
            if (_collection.Recording.Points.Count == 0) {
                _collection.Restart();
                _note = "Nothing was recorded; see the mod log. Record it again.";
                Modding.Logger.LogError($"[Sincroniza Debug] The way out of {item.FightId} had no points; not saved.");
                return;
            }
            var position = hero.transform.position;
            var path = _collection.Finish(position.x, position.y, hero.cState.onGround);
            Directory.CreateDirectory(Folder);
            var copy = string.IsNullOrEmpty(_copy) ? "" : $"-{_copy}";
            var sideName = _collection.Side == RetreatSide.Single ? "" : "-" + _collection.Side.ToString().ToLowerInvariant();
            var file = Path.Combine(Folder, $"{item.FightId}{sideName}{copy}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            var settings = new JsonSerializerSettings { ContractResolver = new CamelCasePropertyNamesContractResolver(), Formatting = Formatting.Indented };
            File.WriteAllText(file, JsonConvert.SerializeObject(new { fightId = item.FightId, scene = item.Scene, side = _collection.Side.ToString().ToLowerInvariant(), height = item.Height, fork = item.Fork, raise = item.Raise, widenLeft = item.WidenLeft, widenRight = item.WidenRight, path }, settings));
            Modding.Logger.Log($"[Sincroniza Debug] Way out of {item.FightId} recorded: {path.Count} points in {file}");
            _note = $"Saved the {SideName(_collection.Side)} of {item.FightId}: {path.Count} points.";
        }

        private static Text Label(Transform parent) {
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

        private sealed class ModLog : ILog {
            public void Debug(string message) { }
            public void Info(string message) { }
            public void Warn(string message) => Modding.Logger.LogWarn("[Sincroniza Debug] " + message);
            public void Error(string message) => Modding.Logger.LogError("[Sincroniza Debug] " + message);
        }
    }
}
