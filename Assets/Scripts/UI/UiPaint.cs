using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 用程式畫的純色圖形：多邊形、左右兩條邊夾出的形狀（可以是凹的）、線和弧，全部自帶 1 單位的柔邊。
/// 畫什麼寫在 <see cref="Paint"/> 裡，內容有變就呼叫 SetVerticesDirty()。血條、護盾、符文環都用它。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiPaint : MaskableGraphic
{
    private const float Feather = 1f;
    private const float TextOversample = 3f;

    public Action<UiPaint> Paint;

    private VertexHelper mesh;

    public static UiPaint Create(string name, Transform parent, Action<UiPaint> paint = null)
    {
        UiPaint result = Node(name, parent).gameObject.AddComponent<UiPaint>();
        result.raycastTarget = false;
        result.Paint = paint;
        return result;
    }

    /// <summary>一個空的 RectTransform，錨點和軸心都在父物件中心</summary>
    public static RectTransform Node(string name, Transform parent, Vector2 position = default, Vector2 size = default)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    /// <summary>粗體字加深色外框；字放大畫再縮回來才不會糊，並用實際字形置中（這個字型的數字會偏上）</summary>
    public static Text Label(string name, Transform parent, Vector2 position, float size, Color color, Color edge,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        RectTransform rect = Node(name, parent, position);
        float x = alignment == TextAnchor.MiddleLeft ? 0f : alignment == TextAnchor.MiddleRight ? 1f : 0.5f;
        rect.pivot = new Vector2(x, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size * 6f, size * 1.6f) * TextOversample;
        rect.localScale = Vector3.one / TextOversample;

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = Mathf.RoundToInt(size * TextOversample);
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = color;
        text.raycastTarget = false;

        rect.gameObject.AddComponent<UiOpticalCenter>();   // 要排在外框前面

        if (edge.a > 0f)
        {
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = edge;
            outline.effectDistance = new Vector2(1.3f, -1.3f) * TextOversample;
        }

        return text;
    }

    public static Color32 Hex(int rgb, float alpha = 1f)
    {
        return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
    }

    public static Color32 Fade(Color32 c, float alpha)
    {
        c.a = (byte)Mathf.RoundToInt(c.a * Mathf.Clamp01(alpha));
        return c;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        mesh = vh;
        Paint?.Invoke(this);
        mesh = null;
    }

    // ---- 形狀 ----

    /// <summary>凸多邊形</summary>
    public void Fill(Color32 tint, IList<Vector2> points, Vector2 offset = default)
    {
        if (points.Count < 3)
            return;

        int start = mesh.currentVertCount;
        for (int i = 0; i < points.Count; i++)
            Vert(points[i] + offset, tint);
        for (int i = 1; i < points.Count - 1; i++)
            mesh.AddTriangle(start, start + i, start + i + 1);

        Edge(tint, points, offset);
    }

    /// <summary>左右兩條邊（點數相同、由上到下）夾出的形狀，左邊可以是凹的弧</summary>
    public void Strip(Color32 tint, IList<Vector2> left, IList<Vector2> right, Vector2 offset = default)
    {
        int start = mesh.currentVertCount;
        for (int i = 0; i < left.Count; i++)
        {
            Vert(left[i] + offset, tint);
            Vert(right[i] + offset, tint);
        }

        for (int i = 0; i < left.Count - 1; i++)
        {
            int a = start + i * 2;
            mesh.AddTriangle(a, a + 1, a + 3);
            mesh.AddTriangle(a, a + 3, a + 2);
        }

        List<Vector2> outline = new List<Vector2>(left);
        for (int i = right.Count - 1; i >= 0; i--)
            outline.Add(right[i]);
        Edge(tint, outline, offset);
    }

    public void Disc(Color32 tint, Vector2 center, float radius)
    {
        Fill(tint, UiShape.Circle(radius, center, 48));
    }

    /// <summary>折線（圓頭）；closed＝頭尾相接</summary>
    public void Line(Color32 tint, float width, IList<Vector2> points, bool closed = false, bool round = true)
    {
        int n = points.Count;
        if (n < 2 || tint.a == 0)
            return;

        float half = Mathf.Max(0f, width * 0.5f - Feather * 0.5f);
        float outer = width * 0.5f + Feather * 0.5f;
        Color32 clear = Fade(tint, 0f);
        int start = mesh.currentVertCount;

        for (int i = 0; i < n; i++)
        {
            Vector2 before = closed || i > 0 ? Normal(points[(i + n - 1) % n], points[i]) : Normal(points[i], points[i + 1]);
            Vector2 after = closed || i < n - 1 ? Normal(points[i], points[(i + 1) % n]) : before;
            Vector2 miter = (before + after) / Mathf.Max(0.5f, 1f + Vector2.Dot(before, after));
            Vert(points[i] + miter * outer, clear);
            Vert(points[i] + miter * half, tint);
            Vert(points[i] - miter * half, tint);
            Vert(points[i] - miter * outer, clear);
        }

        int segments = closed ? n : n - 1;
        for (int i = 0; i < segments; i++)
        {
            int a = start + i * 4;
            int b = start + (i + 1) % n * 4;
            for (int k = 0; k < 3; k++)
            {
                mesh.AddTriangle(a + k, b + k, b + k + 1);
                mesh.AddTriangle(a + k, b + k + 1, a + k + 1);
            }
        }

        if (!closed && round)
        {
            Cap(tint, points[0], points[0] - points[1], half, outer);
            Cap(tint, points[n - 1], points[n - 1] - points[n - 2], half, outer);
        }
    }

    // 半圓的線頭，只往外凸；畫整顆圓的話，半透明的線兩端會疊出一顆深色圓點
    private void Cap(Color32 tint, Vector2 end, Vector2 outward, float half, float outer)
    {
        const int steps = 10;
        float start = Mathf.Atan2(outward.y, outward.x) - Mathf.PI * 0.5f;
        Color32 clear = Fade(tint, 0f);
        int center = mesh.currentVertCount;
        Vert(end, tint);
        for (int i = 0; i <= steps; i++)
        {
            float a = start + Mathf.PI * i / steps;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vert(end + dir * half, tint);
            Vert(end + dir * outer, clear);
        }

        for (int i = 0; i < steps; i++)
        {
            int k = center + 1 + i * 2;
            mesh.AddTriangle(center, k, k + 2);
            mesh.AddTriangle(k, k + 1, k + 3);
            mesh.AddTriangle(k, k + 3, k + 2);
        }
    }

    /// <summary>弧上的點。角度用「順時針、0 度在右邊」（跟示意圖一樣）</summary>
    public static List<Vector2> Arc(Vector2 center, float radius, float from, float to)
    {
        int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) / 5f));
        List<Vector2> points = new List<Vector2>(steps + 1);
        for (int i = 0; i <= steps; i++)
            points.Add(center + Polar(radius, Mathf.Lerp(from, to, i / (float)steps)));
        return points;
    }

    public static Vector2 Polar(float radius, float clockwiseDegrees)
    {
        float a = clockwiseDegrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * radius;
    }

    /// <summary>盾牌：寬 20、高 27.5 的原型乘上 scale</summary>
    public static List<Vector2> Shield(Vector2 center, float scale)
    {
        List<Vector2> points = new List<Vector2> { new Vector2(0f, 13.5f), new Vector2(10f, 10f), new Vector2(10f, 0f) };
        Bezier(points, new Vector2(10f, 0f), new Vector2(10f, -7f), new Vector2(4f, -11f), new Vector2(0f, -14f));
        Bezier(points, new Vector2(0f, -14f), new Vector2(-4f, -11f), new Vector2(-10f, -7f), new Vector2(-10f, 0f));
        points.Add(new Vector2(-10f, 10f));
        for (int i = 0; i < points.Count; i++)
            points[i] = center + points[i] * scale;
        return points;
    }

    private static void Bezier(List<Vector2> points, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 6f;
            float u = 1f - t;
            points.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
        }
    }

    public static Vector2[] Hexagon(Vector2 center, float width, float height, float tip, float corner)
    {
        Vector2[] points = UiShape.Hexagon(width, height, tip, corner);
        for (int i = 0; i < points.Length; i++)
            points[i] += center;
        return points;
    }

    // 沿著外框補一圈由實到透明的柔邊
    private void Edge(Color32 tint, IList<Vector2> points, Vector2 offset)
    {
        int n = points.Count;
        float area = 0f;
        for (int i = 0, j = n - 1; i < n; j = i++)
            area += points[j].x * points[i].y - points[i].x * points[j].y;
        float side = area >= 0f ? -1f : 1f;   // 往外的方向

        Color32 clear = Fade(tint, 0f);
        int start = mesh.currentVertCount;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = Normal(points[(i + n - 1) % n], points[i]);
            Vector2 b = Normal(points[i], points[(i + 1) % n]);
            Vector2 miter = (a + b) / Mathf.Max(0.5f, 1f + Vector2.Dot(a, b));
            Vert(points[i] + offset, tint);
            Vert(points[i] + offset + miter * side * Feather, clear);
        }

        for (int i = 0; i < n; i++)
        {
            int a = start + i * 2;
            int b = start + (i + 1) % n * 2;
            mesh.AddTriangle(a, b, b + 1);
            mesh.AddTriangle(a, b + 1, a + 1);
        }
    }

    // 兩點重合時回傳零向量
    private static Vector2 Normal(Vector2 from, Vector2 to)
    {
        Vector2 dir = (to - from).normalized;
        return new Vector2(-dir.y, dir.x);
    }

    private void Vert(Vector2 position, Color32 tint)
    {
        mesh.AddVert(position, tint * color, Vector2.zero);
    }
}
