using UnityEngine;

/// <summary>法陣連線的幾何判定：線不能交叉、不能跨過別的點。</summary>
public static class GestureBoardRules
{
    /// <summary>跨點的判定半徑 = 圖示半徑的這個比例</summary>
    public const float SkipRadiusRatio = 0.6f;

    /// <summary>王的牆有多長</summary>
    public const float WallLength = 240f;

    /// <summary>牆能出現的位置：擋在哪兩個相鄰的點中間。前 8 個是中心和外圈，後 8 個是外圈一圈。</summary>
    public static readonly (int a, int b)[] WallSpots =
    {
        (9, 1), (9, 8), (9, 2), (9, 6), (9, 4), (9, 7), (9, 3), (9, 5),
        (1, 8), (8, 2), (2, 6), (6, 4), (4, 7), (7, 3), (3, 5), (5, 1)
    };

    /// <summary>牆的兩端：在兩點正中間，跟兩點的連線垂直</summary>
    public static void WallSegment(Vector2 a, Vector2 b, out Vector2 from, out Vector2 to)
    {
        Vector2 middle = (a + b) * 0.5f;
        Vector2 along = (b - a).normalized;
        Vector2 half = new Vector2(-along.y, along.x) * (WallLength * 0.5f);
        from = middle - half;
        to = middle + half;
    }

    /// <summary>兩段線是否相交。只算真的穿過去或疊在一起，共用端點不算。</summary>
    public static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float d1 = Side(c, d, a);
        float d2 = Side(c, d, b);
        float d3 = Side(a, b, c);
        float d4 = Side(a, b, d);
        return d1 * d2 < 0f && d3 * d4 < 0f;
    }

    public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float length = ab.sqrMagnitude;
        float t = length > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / length) : 0f;
        return Vector2.Distance(point, a + ab * t);
    }

    // 在線的哪一邊：1、-1，落在線上是 0
    private static float Side(Vector2 from, Vector2 to, Vector2 point)
    {
        Vector2 line = to - from;
        Vector2 offset = point - from;
        float cross = line.x * offset.y - line.y * offset.x;
        return Mathf.Abs(cross) < 0.01f ? 0f : Mathf.Sign(cross);
    }
}
