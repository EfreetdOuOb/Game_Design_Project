using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 純色的凸多邊形（圓、六角形、菱形、梯形…），可以疊好幾圈邊框，外緣自帶 1 單位的柔邊。
/// 只在執行時用程式建立；顏色寫在各圈裡，Graphic.color 是整體再乘上去的顏色（平常保持白色）。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiShape : MaskableGraphic
{
    /// <summary>由外往內的一圈：寬度和顏色。最後一圈是中間的填色（寬度不用）</summary>
    public struct Band
    {
        public float width;
        public Color32 color;

        public Band(Color32 color, float width = 0f)
        {
            this.color = color;
            this.width = width;
        }
    }

    private const float Feather = 1f;

    private Vector2[] points;
    private Band[] bands;

    public static UiShape Create(string shapeName, Transform parent)
    {
        GameObject go = new GameObject(shapeName, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        UiShape shape = go.AddComponent<UiShape>();
        shape.raycastTarget = false;
        return shape;
    }

    /// <param name="outline">凸多邊形的頂點（本地座標），順時針逆時針都可以</param>
    public void Set(Vector2[] outline, params Band[] layers)
    {
        if (SignedArea(outline) < 0f)
            System.Array.Reverse(outline);

        points = outline;
        bands = layers;
        SetVerticesDirty();
    }

    /// <summary>形狀不變、只換各圈的顏色和寬度</summary>
    public void Paint(params Band[] layers)
    {
        bands = layers;
        SetVerticesDirty();
    }

    public static Vector2[] Circle(float radius, Vector2 center = default, int sides = 64)
    {
        Vector2[] result = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            result[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        return result;
    }

    /// <summary>左右尖的六角形</summary>
    public static Vector2[] Hexagon(float width, float height, float tip, float corner)
    {
        float w = width * 0.5f;
        float h = height * 0.5f;
        return Rounded(new[]
        {
            new Vector2(-w, 0f), new Vector2(-w + tip, -h), new Vector2(w - tip, -h),
            new Vector2(w, 0f), new Vector2(w - tip, h), new Vector2(-w + tip, h)
        }, corner);
    }

    /// <summary>兩端寬度不同的線段</summary>
    public static Vector2[] Taper(Vector2 from, Vector2 to, float fromWidth, float toWidth)
    {
        Vector2 dir = (to - from).normalized;
        Vector2 side = new Vector2(-dir.y, dir.x) * 0.5f;
        return new[] { from - side * fromWidth, to - side * toWidth, to + side * toWidth, from + side * fromWidth };
    }

    public static Vector2[] Rounded(Vector2[] corners, float radius, int steps = 4)
    {
        if (radius <= 0f)
            return corners;

        List<Vector2> result = new List<Vector2>(corners.Length * (steps + 1));
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 p = corners[i];
            Vector2 prev = corners[(i + corners.Length - 1) % corners.Length];
            Vector2 next = corners[(i + 1) % corners.Length];
            Vector2 a = Vector2.MoveTowards(p, prev, Mathf.Min(radius, Vector2.Distance(p, prev) * 0.45f));
            Vector2 b = Vector2.MoveTowards(p, next, Mathf.Min(radius, Vector2.Distance(p, next) * 0.45f));
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                result.Add(Vector2.Lerp(Vector2.Lerp(a, p, t), Vector2.Lerp(p, b, t), t));
            }
        }

        return result.ToArray();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points == null || points.Length < 3 || bands == null || bands.Length == 0)
            return;

        Color32 edge = bands[0].color;
        Color32 clear = new Color32(edge.r, edge.g, edge.b, 0);
        AddRing(vh, Offset(-Feather * 0.5f), Offset(Feather * 0.5f), clear, edge);

        float inset = Feather * 0.5f;
        float depth = 0f;
        for (int i = 0; i < bands.Length - 1; i++)
        {
            depth += bands[i].width;
            AddRing(vh, Offset(inset), Offset(depth), bands[i].color, bands[i].color);
            inset = depth;
        }

        Color32 fill = bands[bands.Length - 1].color;
        if (fill.a == 0)
            return;

        Vector2[] inner = Offset(inset);
        int start = vh.currentVertCount;
        for (int i = 0; i < inner.Length; i++)
            vh.AddVert(inner[i], fill * color, Vector2.zero);
        for (int i = 1; i < inner.Length - 1; i++)
            vh.AddTriangle(start, start + i, start + i + 1);
    }

    private void AddRing(VertexHelper vh, Vector2[] outer, Vector2[] inner, Color32 outerColor, Color32 innerColor)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i < outer.Length; i++)
        {
            vh.AddVert(outer[i], outerColor * color, Vector2.zero);
            vh.AddVert(inner[i], innerColor * color, Vector2.zero);
        }

        for (int i = 0; i < outer.Length; i++)
        {
            int a = start + i * 2;
            int b = start + (i + 1) % outer.Length * 2;
            vh.AddTriangle(a, b, b + 1);
            vh.AddTriangle(a, b + 1, a + 1);
        }
    }

    // 逆時針凸多邊形往內縮 d（負的就是往外）
    private Vector2[] Offset(float d)
    {
        int n = points.Length;
        Vector2[] result = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = Inward(points[(i + n - 1) % n], points[i]);
            Vector2 b = Inward(points[i], points[(i + 1) % n]);
            result[i] = points[i] + (a + b) / Mathf.Max(0.2f, 1f + Vector2.Dot(a, b)) * d;
        }

        return result;
    }

    private static Vector2 Inward(Vector2 from, Vector2 to)
    {
        Vector2 dir = (to - from).normalized;
        return new Vector2(-dir.y, dir.x);
    }

    private static float SignedArea(Vector2[] p)
    {
        float area = 0f;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            area += p[j].x * p[i].y - p[i].x * p[j].y;
        return area;
    }
}
