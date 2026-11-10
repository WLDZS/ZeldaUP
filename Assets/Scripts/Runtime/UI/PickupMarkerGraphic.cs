using UnityEngine;

/// <summary>轻量的悬浮拾取定位符：空心菱形、短引线和落点，不改变物品材质。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PickupMarkerGraphic : UnityEngine.UI.MaskableGraphic
{
    private const float Edge = 1f;

    protected override void OnEnable()
    {
        raycastTarget = false;
        base.OnEnable();
    }

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
    {
        vertices.Clear();
        var shadow = new Color(.04f, .08f, .06f, color.a * .18f);
        DrawMarker(vertices, new Vector2(0f, -1.4f), shadow);
        DrawMarker(vertices, Vector2.zero, color);

        // 以36×68参考单位绘制，再随RectTransform适配；不需要贴图或专用材质。
        Rect rect = GetPixelAdjustedRect();
        var vertex = UIVertex.simpleVert;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.position = new Vector3(rect.center.x + vertex.position.x * rect.width / 36f,
                rect.yMin + vertex.position.y * rect.height / 68f, 0f);
            vertices.SetUIVertex(vertex, i);
        }
    }

    private static void DrawMarker(UnityEngine.UI.VertexHelper vertices, Vector2 offset, Color tint)
    {
        // 菱形的四条边共用闭合顶点，避免角部重叠变粗。
        const float radius = 12f;
        const float halfWidth = 1.6f;
        float normalScale = Mathf.Sqrt(2f);
        float outer = radius + halfWidth * normalScale;
        float inner = radius - halfWidth * normalScale;
        int start = vertices.currentVertCount;
        var center = new Vector2(0f, 51.5f) + offset;
        AddDiamondRing(vertices, center, outer + Edge * normalScale, Transparent(tint));
        AddDiamondRing(vertices, center, outer, tint);
        AddDiamondRing(vertices, center, inner, tint);
        AddDiamondRing(vertices, center, inner - Edge * normalScale, Transparent(tint));
        for (int band = 0; band < 3; band++)
            for (int corner = 0; corner < 4; corner++)
                AddQuad(vertices, start + band * 4 + corner, start + band * 4 + (corner + 1) % 4,
                    start + (band + 1) * 4 + (corner + 1) % 4, start + (band + 1) * 4 + corner);

        Color line = tint;
        line.a *= .8f;
        AddRectangle(vertices, new Rect(offset.x - .8f, offset.y + 15f, 1.6f, 16f), line);
        AddDot(vertices, new Vector2(0f, 6f) + offset, 2.5f, tint);
    }

    private static void AddDiamondRing(UnityEngine.UI.VertexHelper vertices, Vector2 center, float radius, Color tint)
    {
        vertices.AddVert(center + Vector2.up * radius, tint, Vector2.zero);
        vertices.AddVert(center + Vector2.right * radius, tint, Vector2.zero);
        vertices.AddVert(center + Vector2.down * radius, tint, Vector2.zero);
        vertices.AddVert(center + Vector2.left * radius, tint, Vector2.zero);
    }

    private static void AddRectangle(UnityEngine.UI.VertexHelper vertices, Rect rect, Color tint)
    {
        int start = vertices.currentVertCount;
        AddRectangleRing(vertices, Rect.MinMaxRect(rect.xMin - Edge, rect.yMin - Edge,
            rect.xMax + Edge, rect.yMax + Edge), Transparent(tint));
        AddRectangleRing(vertices, rect, tint);
        for (int corner = 0; corner < 4; corner++)
            AddQuad(vertices, start + corner, start + (corner + 1) % 4,
                start + 4 + (corner + 1) % 4, start + 4 + corner);
        AddQuad(vertices, start + 4, start + 5, start + 6, start + 7);
    }

    private static void AddRectangleRing(UnityEngine.UI.VertexHelper vertices, Rect rect, Color tint)
    {
        vertices.AddVert(new Vector2(rect.xMin, rect.yMax), tint, Vector2.zero);
        vertices.AddVert(new Vector2(rect.xMax, rect.yMax), tint, Vector2.zero);
        vertices.AddVert(new Vector2(rect.xMax, rect.yMin), tint, Vector2.zero);
        vertices.AddVert(new Vector2(rect.xMin, rect.yMin), tint, Vector2.zero);
    }

    private static void AddDot(UnityEngine.UI.VertexHelper vertices, Vector2 center, float radius, Color tint)
    {
        const int segments = 16;
        int start = vertices.currentVertCount;
        vertices.AddVert(center, tint, Vector2.zero);
        for (int ring = 0; ring < 2; ring++)
        {
            float size = radius + ring * Edge;
            for (int i = 0; i < segments; i++)
            {
                float angle = -i * Mathf.PI * 2f / segments;
                vertices.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size,
                    ring == 0 ? tint : Transparent(tint), Vector2.zero);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            vertices.AddTriangle(start, start + 1 + i, start + 1 + next);
            AddQuad(vertices, start + 1 + i, start + 1 + segments + i,
                start + 1 + segments + next, start + 1 + next);
        }
    }

    private static Color Transparent(Color value) => new Color(value.r, value.g, value.b, 0f);

    private static void AddQuad(UnityEngine.UI.VertexHelper vertices, int a, int b, int c, int d)
    {
        vertices.AddTriangle(a, b, c);
        vertices.AddTriangle(c, d, a);
    }
}
