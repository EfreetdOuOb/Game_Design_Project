using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 地圖的所有路線：一個 Graphic 把每條微彎的虛線畫成網格，由 <see cref="MapController"/> 建立並給資料。
/// </summary>
public class MapLines : MaskableGraphic
{
    [Serializable]
    public struct Style
    {
        public Color color;
        public float width;
        public float dash;
        public float gap;

        public Style(Color32 color, float width, float dash, float gap)
        {
            this.color = color;
            this.width = width;
            this.dash = dash;
            this.gap = gap;
        }
    }

    public struct Line
    {
        public Vector2 from;
        public Vector2 to;
        /// <summary>中段往旁邊偏多少（正負決定方向）</summary>
        public float bend;
        /// <summary>兩端各離節點中心多遠才開始畫</summary>
        public float fromClearance;
        public float toClearance;
        public Style style;
    }

    private const int Samples = 48;
    private const float Feather = 1f;

    private readonly List<Line> lines = new List<Line>();
    private readonly Vector2[] points = new Vector2[Samples + 1];
    private readonly float[] lengths = new float[Samples + 1];
    private readonly List<Vector2> dashPoints = new List<Vector2>();

    /// <summary>照清單順序畫，後面的蓋在前面上</summary>
    public void SetLines(List<Line> source)
    {
        lines.Clear();
        lines.AddRange(source);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        for (int i = 0; i < lines.Count; i++)
            AddLine(vh, lines[i]);
    }

    private void AddLine(VertexHelper vh, Line line)
    {
        Vector2 direction = (line.to - line.from).normalized;
        // 二次貝茲曲線的中點只會偏到控制點的一半，所以控制點偏兩倍
        Vector2 control = (line.from + line.to) * 0.5f + new Vector2(-direction.y, direction.x) * (line.bend * 2f);

        for (int i = 0; i <= Samples; i++)
        {
            float t = i / (float)Samples;
            float u = 1f - t;
            points[i] = u * u * line.from + 2f * u * t * control + t * t * line.to;
            lengths[i] = i == 0 ? 0f : lengths[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        // 停在節點外面
        float start = 0f;
        float end = lengths[Samples];
        for (int i = 0; i <= Samples; i++)
        {
            start = lengths[i];
            if (Vector2.Distance(points[i], line.from) >= line.fromClearance)
                break;
        }

        for (int i = Samples; i >= 0; i--)
        {
            end = lengths[i];
            if (Vector2.Distance(points[i], line.to) >= line.toClearance)
                break;
        }

        float dash = Mathf.Max(1f, line.style.dash);
        float step = dash + Mathf.Max(0f, line.style.gap);
        float length = end - start;
        if (length <= 0f)
            return;

        // 兩端留一樣多的空白
        float offset = length > dash ? (length - dash) % step * 0.5f : 0f;
        for (float s = start + offset; s < end - 1f; s += step)
            AddDash(vh, s, Mathf.Min(s + dash, end), line.style);
    }

    private void AddDash(VertexHelper vh, float from, float to, Style style)
    {
        dashPoints.Clear();
        dashPoints.Add(PointAt(from));
        for (int i = 0; i <= Samples; i++)
        {
            if (lengths[i] > from + 0.5f && lengths[i] < to - 0.5f)
                dashPoints.Add(points[i]);
        }

        dashPoints.Add(PointAt(to));

        float half = style.width * 0.5f;
        Color32 solid = style.color * color;
        Color32 clear = solid;
        clear.a = 0;

        for (int i = 0; i < dashPoints.Count; i++)
        {
            Vector2 tangent = (dashPoints[Mathf.Min(i + 1, dashPoints.Count - 1)] - dashPoints[Mathf.Max(i - 1, 0)]).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            int index = vh.currentVertCount;

            vh.AddVert(dashPoints[i] + normal * (half + Feather * 0.5f), clear, Vector2.zero);
            vh.AddVert(dashPoints[i] + normal * (half - Feather * 0.5f), solid, Vector2.zero);
            vh.AddVert(dashPoints[i] - normal * (half - Feather * 0.5f), solid, Vector2.zero);
            vh.AddVert(dashPoints[i] - normal * (half + Feather * 0.5f), clear, Vector2.zero);

            if (i == 0)
                continue;

            for (int k = 0; k < 3; k++)
            {
                vh.AddTriangle(index - 4 + k, index + k, index + k + 1);
                vh.AddTriangle(index - 4 + k, index + k + 1, index - 3 + k);
            }
        }
    }

    private Vector2 PointAt(float length)
    {
        for (int i = 1; i <= Samples; i++)
        {
            if (lengths[i] >= length)
                return Vector2.Lerp(points[i - 1], points[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], length));
        }

        return points[Samples];
    }
}
