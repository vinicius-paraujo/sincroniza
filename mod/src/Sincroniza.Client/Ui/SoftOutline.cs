using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Ui;

/// <summary>
/// A dark outline that fades outwards, so text and sprites stay legible over any room without a panel behind
/// them. It draws faint copies of the graphic in rings around it, each ring wider and fainter.
/// </summary>
public sealed class SoftOutline : BaseMeshEffect
{
    private const int CopiesPerRing = 8;

    private static readonly Color Ink = new Color(0.04f, 0.027f, 0.031f, 1f);
    private static readonly (float Radius, float Alpha)[] Rings = { (7f, 0.06f), (4f, 0.14f), (2f, 0.4f) };

    private readonly List<UIVertex> _original = new List<UIVertex>();
    private readonly List<UIVertex> _outlined = new List<UIVertex>();

    public static void Add(Graphic graphic) => graphic.gameObject.AddComponent<SoftOutline>();

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        _original.Clear();
        _outlined.Clear();
        mesh.GetUIVertexStream(_original);

        foreach ((float radius, float alpha) in Rings)
        {
            for (int copy = 0; copy < CopiesPerRing; copy++)
            {
                float angle = 2f * Mathf.PI * copy / CopiesPerRing;
                AddCopy(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, alpha);
            }
        }

        // The graphic itself goes last, over its outline.
        _outlined.AddRange(_original);
        mesh.Clear();
        mesh.AddUIVertexTriangleStream(_outlined);
    }

    private void AddCopy(Vector3 offset, float alpha)
    {
        foreach (UIVertex source in _original)
        {
            UIVertex vertex = source;
            vertex.position += offset;
            vertex.color = new Color(Ink.r, Ink.g, Ink.b, alpha * (source.color.a / 255f));
            _outlined.Add(vertex);
        }
    }
}
