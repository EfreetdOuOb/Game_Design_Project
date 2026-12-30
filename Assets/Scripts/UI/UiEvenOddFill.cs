using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>任意折線圍起來的範圍填色（凹的、自己交叉的都可以，奇偶規則）。頂點是本地座標。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiEvenOddFill : MaskableGraphic
{
    private readonly List<Vector2> points = new List<Vector2>();

    public static UiEvenOddFill Create(string fillName, Transform parent)
    {
        GameObject go = new GameObject(fillName, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        UiEvenOddFill fill = go.AddComponent<UiEvenOddFill>();
        fill.raycastTarget = false;
        return fill;
    }

    public void Set(IReadOnlyList<Vector2> outline)
    {
        points.Clear();
        points.AddRange(outline);
        SetVerticesDirty();
    }

    // 在每個頂點和交點的高度切成水平長條，長條裡的邊不會相交，兩兩一組就是梯形
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int n = points.Count;
        if (n < 3)
            return;

        List<float> heights = new List<float>();
        for (int i = 0; i < n; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % n];
            heights.Add(a.y);
            for (int j = i + 2; j < n; j++)
            {
                Vector2 c = points[j];
                Vector2 d = points[(j + 1) % n];
                if (GestureBoardRules.SegmentsCross(a, b, c, d))
                {
                    Vector2 r = b - a;
                    Vector2 s = d - c;
                    float t = ((c.x - a.x) * s.y - (c.y - a.y) * s.x) / (r.x * s.y - r.y * s.x);
                    heights.Add(a.y + r.y * t);
                }
            }
        }

        heights.Sort();
        List<Vector2> spans = new List<Vector2>();
        for (int h = 1; h < heights.Count; h++)
        {
            float low = heights[h - 1];
            float high = heights[h];
            if (high - low < 0.01f)
                continue;

            float middle = (low + high) * 0.5f;
            spans.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % n];
                if ((a.y > middle) == (b.y > middle))
                    continue;

                float slope = (b.x - a.x) / (b.y - a.y);
                spans.Add(new Vector2(a.x + (low - a.y) * slope, a.x + (high - a.y) * slope));
            }

            spans.Sort((p, q) => (p.x + p.y).CompareTo(q.x + q.y));
            for (int i = 0; i + 1 < spans.Count; i += 2)
            {
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(spans[i].x, low), color, Vector2.zero);
                vh.AddVert(new Vector2(spans[i].y, high), color, Vector2.zero);
                vh.AddVert(new Vector2(spans[i + 1].y, high), color, Vector2.zero);
                vh.AddVert(new Vector2(spans[i + 1].x, low), color, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
