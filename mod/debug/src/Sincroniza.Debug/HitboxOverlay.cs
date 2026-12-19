using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core.Hitboxes;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Outlines the colliders of every enemy and knight of the room, coloured by who drives each body on this copy.
/// The scene host has a colour of its own, so a host change shows at once as the colours of the room swap.
/// </summary>
public sealed class HitboxOverlay : MonoBehaviour
{
    // The bodies are gathered a few times a second; searching the room every frame would cost more than drawing it.
    private const float GatherInterval = 0.2f;

    private static HitboxOverlay s_instance;

    private readonly List<KeyValuePair<GameObject, HitboxRole>> _bodies = new List<KeyValuePair<GameObject, HitboxRole>>();
    private readonly Dictionary<HitboxRole, int> _counts = new Dictionary<HitboxRole, int>();
    private readonly List<string> _broken = new List<string>();
    // Each enemy run here paired with the knight its machines aim at.
    private readonly List<KeyValuePair<GameObject, GameObject>> _aims = new List<KeyValuePair<GameObject, GameObject>>();
    private RoomReading _room = RoomReading.Empty;

    private static readonly Color AimColor = Color.yellow;
    // In screen pixels: half the solid core, and the fading fringe on each side.
    private const float AimCore = 0.5f;
    private const float AimFringe = 1f;
    private Material _material;
    private float _nextGather;

    /// <summary>Whether the outlines are drawn.</summary>
    public static bool Shown { get; set; }

    /// <summary>How many bodies of each role were found in the last gathering, for scenarios and the panel.</summary>
    public static IReadOnlyDictionary<HitboxRole, int> Counts => s_instance._counts;

    /// <summary>The broken entities of the last gathering: which body runs, and the state of both bodies.</summary>
    public static IReadOnlyList<string> BrokenEntities => s_instance._broken;

    /// <summary>Whether this copy was the scene host in the last gathering.</summary>
    public static bool SceneHost => s_instance._room.SceneHost;

    public static void Install()
    {
        var obj = new GameObject("Sincroniza Debug Hitbox Overlay");
        DontDestroyOnLoad(obj);
        s_instance = obj.AddComponent<HitboxOverlay>();
        Camera.onPostRender += s_instance.Draw;
    }

    /// <summary>Gathers the room again at once, so a scenario reads the roles of the current frame.</summary>
    public static void GatherNow() => s_instance.Gather();

    public static Color ColorOf(HitboxRole role)
    {
        switch (role)
        {
            // The scene host's colour, shared by its knight and the entities it runs.
            case HitboxRole.HostEntity:
            case HitboxRole.HostKnight: return new Color(1f, 0.55f, 0f);
            case HitboxRole.Replica: return new Color(0.2f, 0.85f, 1f);
            case HitboxRole.Broken: return Color.red;
            case HitboxRole.Untracked: return Color.magenta;
            case HitboxRole.Shared: return Color.gray;
            case HitboxRole.GuestKnight: return Color.green;
            default: return Color.white;
        }
    }

    private void Update()
    {
        if (!Shown || Time.unscaledTime < _nextGather) return;
        _nextGather = Time.unscaledTime + GatherInterval;
        Gather();
    }

    private void Gather()
    {
        _bodies.Clear();
        _counts.Clear();
        _broken.Clear();
        _aims.Clear();
        _room = RoomReading.Take();
        foreach (EnemyReading enemy in _room.Enemies)
        {
            // Every body shown is drawn, so a duplicate appears twice in red.
            if (enemy.Original != null && enemy.Original.activeInHierarchy) Add(enemy.Original, enemy.Role);
            if (enemy.Replica != null && enemy.Replica.activeInHierarchy) Add(enemy.Replica, enemy.Role);
            if (enemy.Role == HitboxRole.Broken)
            {
                _broken.Add($"runs {(enemy.RunsReplica ? "replica" : "original")}, original {Describe(enemy.Original)}, replica {Describe(enemy.Replica)}");
            }
            if (enemy.Aim != null) _aims.Add(new KeyValuePair<GameObject, GameObject>(enemy.Running, enemy.Aim));
        }
        foreach (KeyValuePair<GameObject, HitboxRole> knight in _room.KnightRoles) Add(knight.Key, knight.Value);
    }

    private static string Describe(GameObject body) =>
        body == null ? "none" : $"{body.name} {(body.activeInHierarchy ? "on" : "off")} parent {(body.transform.parent == null ? "root" : body.transform.parent.name)}";

    private void Add(GameObject body, HitboxRole role)
    {
        _bodies.Add(new KeyValuePair<GameObject, HitboxRole>(body, role));
        _counts[role] = _counts.TryGetValue(role, out int count) ? count + 1 : 1;
    }

    private void Draw(Camera camera)
    {
        if (!Shown || camera != Camera.main || _bodies.Count == 0) return;
        if (_material == null)
        {
            _material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            _material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            // Blending lets the fringe of the aim lines fade into the scene.
            _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }
        _material.SetPass(0);
        GL.PushMatrix();
        GL.Begin(GL.LINES);
        foreach (KeyValuePair<GameObject, HitboxRole> body in _bodies)
        {
            // A body destroyed since the last gathering is skipped until the next one.
            if (body.Key == null || !body.Key.activeInHierarchy) continue;
            GL.Color(ColorOf(body.Value));
            foreach (Collider2D collider in body.Key.GetComponentsInChildren<Collider2D>())
            {
                if (collider.enabled) Outline(collider);
            }
        }
        GL.End();
        DrawAims(camera);
        GL.PopMatrix();
    }

    // A thin line with soft edges reads apart from the hard outlines, and the aimed knight gets a frame of the same line.
    private void DrawAims(Camera camera)
    {
        if (_aims.Count == 0) return;
        GL.Begin(GL.QUADS);
        var framed = new HashSet<GameObject>();
        foreach (KeyValuePair<GameObject, GameObject> aim in _aims)
        {
            if (aim.Key == null || aim.Value == null || !aim.Key.activeInHierarchy) continue;
            Vector2 from = Centre(aim.Key), to = Centre(aim.Value);
            if ((to - from).sqrMagnitude < 0.01f) continue;
            float pixel = WorldPerPixel(camera, aim.Value.transform.position.z);
            SoftLine(from, to, pixel);
            if (framed.Add(aim.Value)) Frame(aim.Value, pixel);
        }
        GL.End();
    }

    // The camera is a perspective one, so a pixel spans a different length at each depth.
    private static float WorldPerPixel(Camera camera, float z)
    {
        float distance = Mathf.Abs(z - camera.transform.position.z);
        return 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
    }

    // A solid core with a fringe that fades to clear on each side, so the edge does not step along a slope.
    private static void SoftLine(Vector2 from, Vector2 to, float pixel)
    {
        Vector2 along = (to - from).normalized;
        Vector2 side = new Vector2(-along.y, along.x) * pixel;
        var clear = new Color(AimColor.r, AimColor.g, AimColor.b, 0f);
        Vector2 core = side * AimCore, outer = side * (AimCore + AimFringe);
        Band(from, to, -core, core, AimColor, AimColor);
        Band(from, to, core, outer, AimColor, clear);
        Band(from, to, -core, -outer, AimColor, clear);
    }

    private static void Band(Vector2 from, Vector2 to, Vector2 inner, Vector2 outer, Color innerColor, Color outerColor)
    {
        GL.Color(innerColor); GL.Vertex(from + inner); GL.Vertex(to + inner);
        GL.Color(outerColor); GL.Vertex(to + outer); GL.Vertex(from + outer);
    }

    private static void Frame(GameObject knight, float pixel)
    {
        Collider2D collider = knight.GetComponent<Collider2D>();
        if (collider == null) return;
        Bounds bounds = collider.bounds;
        float margin = pixel * 4f;
        var min = new Vector2(bounds.min.x - margin, bounds.min.y - margin);
        var max = new Vector2(bounds.max.x + margin, bounds.max.y + margin);
        SoftLine(new Vector2(min.x, min.y), new Vector2(max.x, min.y), pixel);
        SoftLine(new Vector2(max.x, min.y), new Vector2(max.x, max.y), pixel);
        SoftLine(new Vector2(max.x, max.y), new Vector2(min.x, max.y), pixel);
        SoftLine(new Vector2(min.x, max.y), new Vector2(min.x, min.y), pixel);
    }

    private static Vector2 Centre(GameObject body)
    {
        Collider2D collider = body.GetComponent<Collider2D>();
        return collider != null ? (Vector2)collider.bounds.center : (Vector2)body.transform.position;
    }

    private static void Outline(Collider2D collider)
    {
        Transform transform = collider.transform;
        switch (collider)
        {
            case BoxCollider2D box:
                Vector2 half = box.size / 2f;
                Loop(transform, new[]
                {
                    box.offset + new Vector2(-half.x, -half.y), box.offset + new Vector2(half.x, -half.y),
                    box.offset + new Vector2(half.x, half.y), box.offset + new Vector2(-half.x, half.y),
                }, true);
                break;
            case CircleCollider2D circle:
                const int sides = 16;
                Loop(transform, Enumerable.Range(0, sides).Select(i =>
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    return circle.offset + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * circle.radius;
                }).ToArray(), true);
                break;
            case PolygonCollider2D polygon:
                for (int path = 0; path < polygon.pathCount; path++)
                {
                    Loop(transform, polygon.GetPath(path).Select(point => point + polygon.offset).ToArray(), true);
                }
                break;
            case EdgeCollider2D edge:
                Loop(transform, edge.points.Select(point => point + edge.offset).ToArray(), false);
                break;
        }
    }

    private static void Loop(Transform transform, Vector2[] points, bool closed)
    {
        int last = closed ? points.Length : points.Length - 1;
        for (int i = 0; i < last; i++)
        {
            GL.Vertex(transform.TransformPoint(points[i]));
            GL.Vertex(transform.TransformPoint(points[(i + 1) % points.Length]));
        }
    }

    /// <summary>The hitboxes tab of the debug panel: the switch, who is scene host and what each colour means.</summary>
    public static void DrawTab(GUIStyle head, GUIStyle label, GUIStyle dim, GUIStyle button, GUIStyle chosen)
    {
        GUILayout.BeginVertical();
        GUILayout.Label("Hitboxes - outlines coloured by who drives each body on this copy", head);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Shown", Shown ? chosen : button, GUILayout.Width(110))) Shown = true;
        if (GUILayout.Button("Hidden", Shown ? button : chosen, GUILayout.Width(110))) Shown = false;
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Space(4);
        string host = !s_instance._room.Online ? "no session" : s_instance._room.SceneHost ? "this copy" : "another copy";
        GUILayout.Label($"Scene host: {host}", label);
        GUILayout.Space(4);
        foreach (HitboxRole role in (HitboxRole[])Enum.GetValues(typeof(HitboxRole)))
        {
            GUILayout.BeginHorizontal();
            Color previous = GUI.color;
            GUI.color = ColorOf(role);
            GUILayout.Label("■", label, GUILayout.Width(20));
            GUI.color = previous;
            GUILayout.Label(Legend(role), label, GUILayout.Width(420));
            GUILayout.Label(s_instance._counts.TryGetValue(role, out int count) ? count.ToString() : "0", dim);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        Color before = GUI.color;
        GUI.color = AimColor;
        GUILayout.Label("\u2192", label, GUILayout.Width(20));
        GUI.color = before;
        GUILayout.Label("Aim of each enemy run here, with a frame on the knight aimed at; guests show none", label, GUILayout.Width(560));
        GUILayout.Label(s_instance._aims.Count.ToString(), dim);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.EndVertical();
    }

    /// <summary>The knight each enemy run here aims at in the last gathering, by enemy name.</summary>
    public static IEnumerable<string> Aims => s_instance._aims.Where(aim => aim.Key != null && aim.Value != null)
        .Select(aim => $"{aim.Key.name} -> {s_instance._room.NameOf(aim.Value)}");

    private static string Legend(HitboxRole role)
    {
        switch (role)
        {
            case HitboxRole.HostEntity: return "Enemy run here, this copy is scene host";
            case HitboxRole.HostKnight: return "This knight, scene host";
            case HitboxRole.Replica: return "Enemy replica, driven by the scene host";
            case HitboxRole.Broken: return "Enemy with no driver or shown twice";
            case HitboxRole.Untracked: return "Enemy outside HKMP, never replicated";
            case HitboxRole.Shared: return "Controller run on every copy, with no replica";
            case HitboxRole.GuestKnight: return "This knight, not scene host";
            default: return "Another player's knight";
        }
    }
}
