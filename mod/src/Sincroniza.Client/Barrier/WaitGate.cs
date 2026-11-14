using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Sincroniza's own gates, placed where the arena's battle gates close, while someone waits for a fight. Everyone
    /// in the room sees them, but only a knight that waits inside collides with them: the native gates are shared
    /// through HKMP and would also shut out the players still on their way.
    /// </summary>
    public sealed class WaitGate {
        private const int TerrainLayer = 8;
        private const string GateFsm = "BG Control";

        private readonly List<BoxCollider2D> _blocks = new List<BoxCollider2D>();

        private string _measured;
        private float _left, _right, _bottom;

        public string FightId { get; private set; }

        /// <summary>
        /// Whether the position lies inside the arena the named gates enclose: between them, and no lower than
        /// their base. The way into a room can pass beneath the arena, and a knight there has not arrived.
        /// </summary>
        public bool Encloses(Vector2 position, Sincroniza.Core.Bosses.WaitGateSettings settings) {
            if (Anchored(settings))
                return Sincroniza.Core.Bosses.WaitArea.Contains(settings.Anchor.X, settings.Anchor.X, settings.Anchor.Y, settings.Height, position.x, position.y, settings.Below, settings.Raise, settings.WidenLeft, settings.WidenRight);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var key = scene.name + "|" + string.Join("|", settings.Gates.ToArray());
            if (_measured != key) Measure(scene, settings.Gates, key);
            return Sincroniza.Core.Bosses.WaitArea.Contains(_left, _right, _bottom, settings.Height, position.x, position.y, settings.Below, settings.Raise, settings.WidenLeft, settings.WidenRight);
        }

        /// <summary>
        /// The left and right of the named gates and their base, for tools that draw the waiting area; null when
        /// the room holds none of them.
        /// </summary>
        /// <summary>As <see cref="Span(IList{string})"/>, from the anchor when no gates bound the area.</summary>
        public static Rect? Span(Sincroniza.Core.Bosses.WaitGateSettings settings) =>
            Anchored(settings) ? new Rect(settings.Anchor.X, settings.Anchor.Y, 0f, 0f) : Span(settings.Gates);

        // A room the arena closes without gates has its area set from a marked point that stands for them.
        private static bool Anchored(Sincroniza.Core.Bosses.WaitGateSettings settings) =>
            settings.Anchor != null && (settings.Gates == null || settings.Gates.Count == 0);

        public static Rect? Span(IList<string> names) {
            var gates = Gates(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), names).ToList();
            if (gates.Count == 0) return null;
            var bounds = Bounds(gates);
            return new Rect(bounds.x, bounds.z, bounds.y - bounds.x, 0f);
        }

        // Measured once per room: the gates never move, and searching every frame would cost too much.
        private string _told;

        private void Measure(UnityEngine.SceneManagement.Scene scene, IList<string> gates, string key) {
            _left = _bottom = float.MaxValue;
            _right = float.MinValue;
            var found = Gates(scene, gates).ToList();
            // A boss part of the room loads after the room itself, with its gates; measured before then, the area
            // would stay without them for good, so it is measured again until every gate is there.
            _measured = found.Count >= gates.Count ? key : null;
            if (found.Count > 0) {
                var bounds = Bounds(found);
                _left = bounds.x;
                _right = bounds.y;
                _bottom = bounds.z;
            }
            // Measured again every frame while gates are missing; told only when what is found changes.
            var told = key + "#" + found.Count;
            if (_told == told) return;
            _told = told;
            Modding.Logger.Log($"[Sincroniza] Wait area measured in {scene.name}: {found.Count} of {gates.Count} gates, x {_left:F2} to {_right:F2}, base {_bottom:F2}. {Describe(scene, gates)}");
        }

        // Each gate as found, so a room measured differently on two copies can be compared.
        private static string Describe(UnityEngine.SceneManagement.Scene scene, IList<string> names) =>
            string.Join("; ", Found(scene, names).Select(pair => $"{pair.Key}: x {pair.Value.xMin:F2}-{pair.Value.xMax:F2}, y {pair.Value.yMin:F2}-{pair.Value.yMax:F2}{(Lying(pair.Value) ? ", lying" : "")}").ToArray());

        /// <summary>
        /// The waiting area as set for the fight: between the gates moved out or in by each edge's setting, from its
        /// raised base down by the reach below, up to its height, or to the gates' top when it has no limit. Null
        /// when the room holds none of the gates.
        /// </summary>
        public static Rect? Area(Sincroniza.Core.Bosses.WaitGateSettings settings) {
            Vector3 bounds;
            if (Anchored(settings)) bounds = new Vector3(settings.Anchor.X, settings.Anchor.X, settings.Anchor.Y);
            else {
                var gates = Gates(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), settings.Gates).ToList();
                if (gates.Count == 0) return null;
                bounds = Bounds(gates);
            }
            var left = bounds.x - settings.WidenLeft;
            var right = bounds.y + settings.WidenRight;
            var floor = bounds.z + settings.Raise;
            var bottom = floor - settings.Below;
            // With no limit any height counts as inside, so the walls reach well above anything to stand on.
            var top = settings.Height < 0f ? floor + Unlimited : floor + settings.Height;
            return Rect.MinMaxRect(left, bottom, right, top);
        }

        private const float Unlimited = 30f;

        // How thick the walls are around an area with no gates to take their thickness from.
        private const float AnchoredWall = 0.5f;

        // A gate standing up closes the arena at its middle; one lying across, such as a lid over a hole in the
        // floor, spans the arena's floor, so it is the ends of it that bound the arena.
        // A wall on one side of the arena is where it ends there, even where the lid reaches past it; a side with no
        // wall ends where the lid does.
        private static bool Lying(Rect gate) => gate.width > gate.height;

        // Left, right and base of the area before the fight's own settings. Two or more gates bound the arena
        // themselves; a single one is only one end of it, or a lid above it, and needs a starting area of its own.
        private static Vector3 Bounds(IList<Rect> gates) {
            if (gates.Count == 1) {
                var gate = gates[0];
                var below = Physics2D.Raycast(new Vector2(gate.center.x, gate.yMin - 0.1f), Vector2.down, FloorSearch, 1 << TerrainLayer);
                var floor = below.collider != null ? below.point.y : (float?) null;
                var single = Sincroniza.Core.Bosses.WaitArea.SingleGate(gate.xMin, gate.xMax, gate.yMin, gate.yMax, floor);
                return new Vector3(single.Left, single.Right, single.Bottom);
            }
            var sides = Sides(gates);
            return new Vector3(sides.x, sides.y, gates.Min(gate => gate.yMin));
        }

        // A lid can stand well above the floor of the arena it closes.
        private const float FloorSearch = 20f;

        private static Vector2 Sides(IList<Rect> gates) {
            var standing = gates.Where(gate => !Lying(gate)).ToList();
            var lying = gates.Where(Lying).ToList();
            if (lying.Count == 0) return new Vector2(standing.Min(gate => gate.center.x), standing.Max(gate => gate.center.x));
            var lidLeft = lying.Min(gate => gate.xMin);
            var lidRight = lying.Max(gate => gate.xMax);
            var middle = (lidLeft + lidRight) / 2f;
            var walledLeft = standing.Where(gate => gate.center.x < middle).ToList();
            var walledRight = standing.Where(gate => gate.center.x >= middle).ToList();
            var left = walledLeft.Count > 0 ? walledLeft.Max(gate => gate.center.x) : lidLeft;
            var right = walledRight.Count > 0 ? walledRight.Min(gate => gate.center.x) : lidRight;
            return new Vector2(left, right);
        }

        /// <summary>
        /// Places the gates of the given fight, once, on the two sides of its waiting area, so what blocks the knight
        /// is the area it counts as waiting in.
        /// </summary>
        public void Show(string fightId, Sincroniza.Core.Bosses.WaitGateSettings settings) {
            if (FightId == fightId) return;
            Hide();
            FightId = fightId;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var gates = Gates(scene, settings.Gates).ToList();
            var shown = Area(settings);
            Modding.Logger.Log($"[Sincroniza] Wait gates of {fightId}: area {(shown is Rect r ? $"x {r.xMin:F2}-{r.xMax:F2}, y {r.yMin:F2}-{r.yMax:F2}" : "none")}; base +{settings.Raise:F2}, left {settings.WidenLeft:F2}, right {settings.WidenRight:F2}, height {settings.Height:F2}. {Describe(scene, settings.Gates)}");
            if (shown is Rect area && (gates.Count > 0 || Anchored(settings))) {
                var width = gates.Count > 0 ? gates.Average(gate => Mathf.Min(gate.width, gate.height)) : AnchoredWall;
                // The area counts the knight by its middle, which stands this far above its feet: the floor is put
                // where the feet of a knight at the area's base are, and the ceiling where its head is at the top.
                var floor = area.yMin - Feet;
                var ceiling = area.yMax;
                var size = new Vector2(width, ceiling - floor + 2f * width);
                var middle = (floor + ceiling) / 2f;
                _blocks.Add(Block(new Vector2(area.xMin, middle), size, false));
                _blocks.Add(Block(new Vector2(area.xMax, middle), size, false));
                // Closed above and below too: a floor can have a way down, such as a hole a lid closes only once the
                // fight begins, and a dash or a fall must not take a waiting knight out through it.
                var across = new Vector2(width, area.width + 2f * width);
                _blocks.Add(Block(new Vector2(area.center.x, floor - width / 2f), across, true));
                _blocks.Add(Block(new Vector2(area.center.x, ceiling + width / 2f), across, true));
            }
            Solid(false);
        }

        // A player who does not host the room sees HKMP's copies of the gates, which Unity names "(Clone)".
        private static string Name(GameObject gate) {
            const string clone = "(Clone)";
            var name = gate.name;
            return name.EndsWith(clone) ? name.Substring(0, name.Length - clone.Length) : name;
        }

        private static IEnumerable<Rect> Gates(UnityEngine.SceneManagement.Scene scene, IList<string> names) =>
            Found(scene, names).Select(pair => pair.Value);

        private static IEnumerable<KeyValuePair<string, Rect>> Found(UnityEngine.SceneManagement.Scene scene, IList<string> names) {
            // Inactive gates count too: on a guest's game HKMP switches off the arena that holds them, since the
            // arena only runs on the scene host, yet they still stand where the area is.
            foreach (var machine in Object.FindObjectsOfType<PlayMakerFSM>(true)) {
                // A boss room loaded over its main room keeps some of the arena's gates in the boss part.
                var own = machine.gameObject.scene;
                if (machine.FsmName != GateFsm || (own != scene && own.name != scene.name + "_boss") || !Sincroniza.Core.Bosses.WaitArea.Names(names, own.name, Name(machine.gameObject))) continue;
                var area = machine.GetComponent<BoxCollider2D>();
                if (area == null) continue;
                // The collider's own bounds are empty while the gate is open, so the area is rebuilt from its corners.
                // Through the transform, so a gate turned on its side, such as one closing a hole in the floor, reads
                // as lying across and not as a wall.
                var half = area.size / 2f;
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = new Vector2(float.MinValue, float.MinValue);
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f) }) {
                    var point = (Vector2) machine.transform.TransformPoint(area.offset + Vector2.Scale(half, corner));
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                yield return new KeyValuePair<string, Rect>($"{machine.gameObject.name} in {own.name}, turned {machine.transform.eulerAngles.z:0}", Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            }
        }

        /// <summary>Blocks this player's knight, which is only right while it waits inside.</summary>
        public void Solid(bool solid) {
            Continuous(solid);
            foreach (var block in _blocks) {
                if (block == null) continue;
                block.enabled = solid;
                // A gate the knight can walk through looks fainter, so the player outside reads it as passable.
                var glow = block.GetComponentInChildren<WaitGateGlow>();
                if (glow != null) glow.Strength = solid ? 1f : 0.45f;
            }
        }

        // A dash moves the knight further in a physics step than a gate is thick; checked continuously, it stops at
        // the gate instead of passing it. Only while the gates hold the knight, then back as the game had it.
        private CollisionDetectionMode2D? _detection;

        private void Continuous(bool solid) {
            var hero = HeroController.instance;
            var body = hero == null ? null : hero.GetComponent<Rigidbody2D>();
            if (body == null) return;
            if (solid) {
                if (_detection == null) _detection = body.collisionDetectionMode;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            } else if (_detection is CollisionDetectionMode2D previous) {
                body.collisionDetectionMode = previous;
                _detection = null;
            }
        }

        // The fight's settings while its own gates close; Sincroniza's stay until then.
        private Sincroniza.Core.Bosses.WaitGateSettings _closing;
        private float _closingSince;

        // Long enough for any arena's gates to close, so Sincroniza's are never left behind.
        private const float CloseLimit = 3f;

        /// <summary>True while the fight has begun and its own gates are still closing.</summary>
        public bool Closing => _closing != null;

        /// <summary>Takes Sincroniza's gates away once the fight's own gates have closed.</summary>
        public void HideOnceClosed(Sincroniza.Core.Bosses.WaitGateSettings settings) {
            if (settings == null || _blocks.Count == 0) { Hide(); return; }
            _closing = settings;
            _closingSince = Time.unscaledTime;
        }

        /// <summary>Called every frame.</summary>
        public void Tick() {
            if (_closing == null) return;
            var waited = Time.unscaledTime - _closingSince;
            if (!Closed(_closing) && waited < CloseLimit) return;
            Modding.Logger.Log($"[Sincroniza] Wait gates of {FightId} removed {waited:F2} s after the fight began; the arena's own gates {(Closed(_closing) ? "closed" : "did not report closing")}.");
            Hide();
        }

        // A gate is closed once its machine has finished closing; its collider alone does not tell, since some gates
        // keep theirs on while open. A copy whose gates never report it is covered by the time limit.
        private static readonly string[] ClosedStates = { "Close 2", "Double Close" };

        private static bool Closed(Sincroniza.Core.Bosses.WaitGateSettings settings) {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var any = false;
            foreach (var machine in Object.FindObjectsOfType<PlayMakerFSM>()) {
                var own = machine.gameObject.scene;
                if (machine.FsmName != GateFsm || (own != scene && own.name != scene.name + "_boss") || !Sincroniza.Core.Bosses.WaitArea.Names(settings.Gates, own.name, Name(machine.gameObject))) continue;
                any = true;
                if (!ClosedStates.Contains(machine.ActiveStateName)) return false;
            }
            return any;
        }

        public void Hide() {
            _closing = null;
            Continuous(false);
            foreach (var block in _blocks) if (block != null) Object.Destroy(block.gameObject);
            _blocks.Clear();
            FightId = null;
        }

        // How far the knight's middle stands above its feet.
        private const float Feet = 1.3f;

        // A gate is drawn standing; one laid across is the same gate turned, so it looks the same.
        internal static BoxCollider2D Block(Vector2 centre, Vector2 size, bool across) {
            var block = new GameObject("Sincroniza Wait Gate") { layer = TerrainLayer };
            block.transform.position = new Vector3(centre.x, centre.y, 0f);
            if (across) block.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            var collider = block.AddComponent<BoxCollider2D>();
            collider.size = size;

            // The look is a child so it can glow wider than the part that blocks.
            var look = new GameObject("Look");
            look.transform.SetParent(block.transform, false);
            look.transform.localScale = new Vector3(size.x * 2.5f / WaitGateTexture.Aspect, size.y, 1f);
            var sprite = look.AddComponent<SpriteRenderer>();
            sprite.sprite = WaitGateTexture.Sprite();
            sprite.sortingOrder = 10;
            look.AddComponent<WaitGateGlow>().Renderer = sprite;
            return collider;
        }
    }

    /// <summary>A slow breathing of the gate's light, so it reads as a barrier of energy and not as a wall.</summary>
    public sealed class WaitGateGlow : MonoBehaviour {
        public SpriteRenderer Renderer { get; set; }
        public float Strength { get; set; } = 1f;

        private void Update() {
            if (Renderer == null) return;
            var breath = 0.8f + 0.2f * Mathf.Sin(Time.time * 2.4f);
            Renderer.color = new Color(1f, 1f, 1f, Strength * breath);
        }
    }

    /// <summary>
    /// A texture one unit tall in Sincroniza's orange whose alpha draws the gate: a bright core that fades softly to the
    /// sides, faint vertical streaks, and ends that dissolve instead of cutting off.
    /// </summary>
    internal static class WaitGateTexture {
        private const int Width = 32;
        private const int Height = 128;
        private static readonly Color Orange = new Color(1f, 0.55f, 0.1f);
        private static readonly Color Pale = new Color(1f, 0.9f, 0.65f);
        private static Sprite _sprite;

        /// <summary>Width over height of the sprite, so a scale can turn it into any size.</summary>
        public static float Aspect => (float) Width / Height;

        public static Sprite Sprite() {
            if (_sprite != null) return _sprite;
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var random = new System.Random(7);
            var streaks = new float[Width];
            for (var x = 0; x < Width; x++) streaks[x] = 0.75f + 0.25f * (float) random.NextDouble();

            for (var y = 0; y < Height; y++) {
                var v = (y + 0.5f) / Height;
                var ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.12f);
                for (var x = 0; x < Width; x++) {
                    var u = ((x + 0.5f) / Width - 0.5f) * 2f;
                    var core = Mathf.Exp(-u * u / 0.02f);
                    var halo = Mathf.Exp(-u * u / 0.18f) * 0.45f;
                    var alpha = Mathf.Clamp01((core + halo) * streaks[x]) * ends;
                    // The core turns pale so the centre of the gate shines.
                    var colour = Color.Lerp(Orange, Pale, core);
                    colour.a = alpha;
                    texture.SetPixel(x, y, colour);
                }
            }
            texture.Apply();
            _sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f), Height, 0, SpriteMeshType.FullRect);
            return _sprite;
        }
    }
}
