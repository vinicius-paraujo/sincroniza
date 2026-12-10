using System;
using UnityEngine;

namespace Sincroniza.Client.Ui;

/// <summary>
/// Simple shapes drawn in code, so the mod ships no image files.
/// </summary>
public static class DrawnSprites
{
    private static Sprite s_band;
    private static Sprite s_mist;
    private static Sprite s_glow;
    private static Sprite s_maskFilled;
    private static Sprite s_maskOutline;
    private static Sprite s_fadeIn;
    private static Sprite s_arrow;
    private static Sprite s_dreamRim;
    private static Sprite s_dot;
    private static Sprite s_bug;

    /// <summary>A horizontal band that fades out at both ends.</summary>
    public static Sprite Band => s_band ? s_band : s_band = Draw(256, 4, (x, y) =>
    {
        float edge = Math.Min(x, 1 - x);
        return Mathf.Clamp01(edge / 0.22f);
    });

    /// <summary>
    /// A wide, soft patch of shadow that is darkest in the centre and fades to nothing at the rim, so text
    /// stays legible over any room without a hard band edge.
    /// </summary>
    public static Sprite Mist => s_mist ? s_mist : s_mist = Draw(256, 128, (x, y) =>
    {
        float distance = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
        const float core = 0.45f;
        const float coreRim = 0.65f;
        return distance < core
            ? Mathf.Lerp(1f, coreRim, distance / core)
            : Mathf.Lerp(coreRim, 0f, (distance - core) / (1f - core));
    });

    /// <summary>A soft round glow, brightest in the centre.</summary>
    public static Sprite Glow => s_glow ? s_glow : s_glow = Draw(128, 128, (x, y) =>
    {
        float distance = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
        return Mathf.Pow(Mathf.Clamp01(1 - distance), 2f);
    });

    /// <summary>A mask shape, filled, for a player who arrived.</summary>
    public static Sprite MaskFilled => s_maskFilled ? s_maskFilled : s_maskFilled = Draw(48, 62, (x, y) => Mask(x, y, filled: true));

    /// <summary>A mask shape, outlined, for a player still on the way.</summary>
    public static Sprite MaskOutline => s_maskOutline ? s_maskOutline : s_maskOutline = Draw(48, 62, (x, y) => Mask(x, y, filled: false));

    /// <summary>The menu-style arrow pointing right: a blade with a short stem and an open tip.</summary>
    public static Sprite Arrow => s_arrow ? s_arrow : s_arrow = Draw(48, 48, (x, y) => ArrowShape(x * 24, (1 - y) * 24));

    /// <summary>A light rim around a 16:9 screen: a thin bright edge over a wider, faint one.</summary>
    public static Sprite DreamRim => s_dreamRim ? s_dreamRim : s_dreamRim = Draw(320, 180, (x, y) =>
    {
        float edge = Math.Min(Math.Min(x, 1 - x), Math.Min(y, 1 - y) * 9f / 16f);
        float thin = 0.85f * Mathf.Pow(Mathf.Clamp01(1 - edge / 0.014f), 2f);
        float wide = 0.28f * Mathf.Clamp01(1 - edge / 0.06f);
        return Math.Max(thin, wide);
    });

    /// <summary>A small soft dot, for particles.</summary>
    public static Sprite Dot => s_dot ? s_dot : s_dot = Draw(16, 16, (x, y) =>
        Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f));

    /// <summary>A beetle seen from above, for the button that reports a bug.</summary>
    public static Sprite Bug => s_bug ? s_bug : s_bug = Draw(96, 96, BugShape);

    /// <summary>A horizontal line that is transparent on the left and solid on the right.</summary>
    public static Sprite FadeIn => s_fadeIn ? s_fadeIn : s_fadeIn = Draw(256, 4, (x, y) => x);

    // The arrow in a 24-unit box, y pointing down: a filled blade, a stem and a chevron at the tip.
    private static float ArrowShape(float x, float y)
    {
        if (InTriangle(x, y, 5f, 4.5f, 15.5f, 12f, 7.2f, 12f) || InTriangle(x, y, 5f, 19.5f, 15.5f, 12f, 7.2f, 12f)) return 1f;
        if (NearSegment(x, y, 15.5f, 12f, 20f, 12f) || NearSegment(x, y, 18f, 9.6f, 20.4f, 12f)
            || NearSegment(x, y, 20.4f, 12f, 18f, 14.4f)) return 1f;
        return 0f;
    }

    private static bool InTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        bool negative = d1 < 0 || d2 < 0 || d3 < 0;
        bool positive = d1 > 0 || d2 > 0 || d3 > 0;
        return !(negative && positive);
    }

    private static bool NearSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        var segment = new Vector2(bx - ax, by - ay);
        float t = Mathf.Clamp01(Vector2.Dot(new Vector2(px - ax, py - ay), segment) / segment.sqrMagnitude);
        return Vector2.Distance(new Vector2(px, py), new Vector2(ax, ay) + segment * t) <= 0.6f;
    }

    // An egg shape, wider at the top like the game's masks.
    private static float Mask(float x, float y, bool filled)
    {
        float dx = (x - 0.5f) / 0.46f;
        float dy = (y - 0.52f) / (y > 0.52f ? 0.46f : 0.5f);
        float radius = Mathf.Sqrt(dx * dx + dy * dy);
        if (radius > 1f) return 0f;
        return filled || radius > 0.78f ? 1f : 0f;
    }

    // The beetle in a unit box, y pointing up: a split shell, a head, three legs a side and two antennae.
    private static float BugShape(float x, float y)
    {
        const float pixel = 1f / 96;
        float shell = Ellipse(x, y, 0.5f, 0.4f, 0.2f, 0.27f);
        float head = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.73f)) - 0.1f;
        float limbs = float.MaxValue;
        foreach (float side in new[] { -1f, 1f })
        {
            limbs = Math.Min(limbs, Segment(x, y, 0.5f + side * 0.15f, 0.52f, 0.5f + side * 0.36f, 0.62f));
            limbs = Math.Min(limbs, Segment(x, y, 0.5f + side * 0.18f, 0.4f, 0.5f + side * 0.4f, 0.4f));
            limbs = Math.Min(limbs, Segment(x, y, 0.5f + side * 0.15f, 0.27f, 0.5f + side * 0.35f, 0.14f));
            limbs = Math.Min(limbs, Segment(x, y, 0.5f + side * 0.05f, 0.8f, 0.5f + side * 0.16f, 0.95f));
        }
        float body = Math.Min(shell, head);
        float lines = limbs - 0.028f;
        float filled = Mathf.Clamp01(0.5f - Math.Min(body, lines) / pixel);
        // The gap between the wing cases and the one under the head show the shell as a beetle's.
        bool seam = Math.Abs(x - 0.5f) < 0.016f && y < 0.6f;
        bool neck = Math.Abs(y - 0.645f) < 0.014f && Math.Abs(x - 0.5f) < 0.16f;
        return seam || neck ? 0 : filled;
    }

    private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return (Mathf.Sqrt(dx * dx + dy * dy) - 1) * Math.Min(rx, ry);
    }

    private static float Segment(float x, float y, float ax, float ay, float bx, float by)
    {
        var p = new Vector2(x, y);
        var a = new Vector2(ax, ay);
        Vector2 ab = new Vector2(bx, by) - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    private static Sprite Draw(int width, int height, Func<float, float, float> alpha)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float a = alpha((x + 0.5f) / width, (y + 0.5f) / height);
                texture.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
    }
}
