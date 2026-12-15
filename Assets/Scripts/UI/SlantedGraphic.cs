using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 斜切的色塊：四個角可以各自往內縮，拉出梯形、平行四邊形、三角形，還可以加上和遊戲外框同款的雙線描邊。
/// 不需要圖檔，邊緣有一圈淡出所以不會有鋸齒。
/// 點擊範圍就是看得到的形狀，斜邊外面的空白不會擋到後面的東西。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SlantedGraphic : MaskableGraphic, ICanvasRaycastFilter
{
    private const float Feather = 1.5f;
    private const float MaxMiter = 4f;

    [Header("四個角往內縮多少（像素）")]
    [SerializeField] private float _topLeft;
    [SerializeField] private float _topRight;
    [SerializeField] private float _bottomRight;
    [SerializeField] private float _bottomLeft;

    [Header("描邊（寬度 0 = 沒有）")]
    [SerializeField] private Color _lineColor = Color.white;
    [SerializeField, Min(0f)] private float _lineWidth;
    [Tooltip("裡面再一條細線，離外框多遠")]
    [SerializeField, Min(0f)] private float _innerLineGap = 7f;
    [SerializeField, Min(0f)] private float _innerLineWidth;

    private readonly List<Vector2> points = new List<Vector2>(4);
    private readonly List<Vector2> miters = new List<Vector2>(4);

    public Color LineColor
    {
        get => _lineColor;
        set
        {
            _lineColor = value;
            SetVerticesDirty();
        }
    }

    public void SetInsets(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        _topLeft = topLeft;
        _topRight = topRight;
        _bottomRight = bottomRight;
        _bottomLeft = bottomLeft;
        SetVerticesDirty();
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local))
            return false;

        CollectPoints();
        for (int i = 0; i < points.Count; i++)
        {
            // 順時針排列，點在每一條邊的右側就是在裡面
            if (Cross(points[(i + 1) % points.Count] - points[i], local - points[i]) > 0f)
                return false;
        }

        return points.Count >= 3;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        CollectPoints();
        int count = points.Count;
        if (count < 3)
            return;

        miters.Clear();
        for (int i = 0; i < count; i++)
        {
            Vector2 before = Outward(points[(i + count - 1) % count], points[i]);
            Vector2 after = Outward(points[i], points[(i + 1) % count]);
            Vector2 miter = (before + after).normalized;
            miters.Add(miter * Mathf.Min(MaxMiter, 1f / Mathf.Max(0.01f, Vector2.Dot(miter, after))));
        }

        const float half = Feather * 0.5f;
        int fill = AddLoop(vh, half, color, 1f);
        for (int i = 2; i < count; i++)
            vh.AddTriangle(fill, fill + i - 1, fill + i);
        Bridge(vh, AddLoop(vh, -half, color, 0f), fill);

        AddLine(vh, 0f, _lineWidth);
        AddLine(vh, _lineWidth + _innerLineGap, _innerLineWidth);
    }

    // 沿著外框往內 inset 像素的一條線，內外兩側各有一圈淡出
    private void AddLine(VertexHelper vh, float inset, float width)
    {
        if (width <= 0f || _lineColor.a <= 0f)
            return;

        const float half = Feather * 0.5f;
        int outerClear = AddLoop(vh, inset - half, _lineColor, 0f);
        int outerSolid = AddLoop(vh, inset + half, _lineColor, 1f);
        int innerSolid = AddLoop(vh, inset + Mathf.Max(half, width - half), _lineColor, 1f);
        int innerClear = AddLoop(vh, inset + Mathf.Max(half, width - half) + Feather, _lineColor, 0f);
        Bridge(vh, outerClear, outerSolid);
        Bridge(vh, outerSolid, innerSolid);
        Bridge(vh, innerSolid, innerClear);
    }

    // 把外框往內縮 inset 像素的一圈頂點，回傳第一個頂點的編號
    private int AddLoop(VertexHelper vh, float inset, Color tint, float alpha)
    {
        int first = vh.currentVertCount;
        Color32 vertexColor = new Color(tint.r, tint.g, tint.b, tint.a * alpha);
        for (int i = 0; i < points.Count; i++)
            vh.AddVert(points[i] - miters[i] * inset, vertexColor, Vector2.zero);
        return first;
    }

    private void Bridge(VertexHelper vh, int outer, int inner)
    {
        for (int i = 0; i < points.Count; i++)
        {
            int next = (i + 1) % points.Count;
            vh.AddTriangle(inner + i, outer + i, outer + next);
            vh.AddTriangle(inner + i, outer + next, inner + next);
        }
    }

    // 順時針：左上、右上、右下、左下；縮到重疊的兩個角只留一個（變成三角形）
    private void CollectPoints()
    {
        Rect r = GetPixelAdjustedRect();
        points.Clear();
        AddPoint(new Vector2(r.xMin + _topLeft, r.yMax));
        AddPoint(new Vector2(r.xMax - _topRight, r.yMax));
        AddPoint(new Vector2(r.xMax - _bottomRight, r.yMin));
        AddPoint(new Vector2(r.xMin + _bottomLeft, r.yMin));
    }

    private void AddPoint(Vector2 point)
    {
        if (points.Count > 0 && (points[points.Count - 1] - point).sqrMagnitude < 1f)
            return;
        points.Add(point);
    }

    private static Vector2 Outward(Vector2 from, Vector2 to)
    {
        Vector2 direction = (to - from).normalized;
        return new Vector2(-direction.y, direction.x);
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }
}
