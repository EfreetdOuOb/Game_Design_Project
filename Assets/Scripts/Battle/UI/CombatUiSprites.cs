using UnityEngine;

/// <summary>
/// 戰鬥資訊 UI 用的簡單圖形（護盾、目標箭頭），用程式畫好後快取，不需要美術資源。
/// 圖形本身是灰階，實際顏色由 Image.color 決定（邊框會比內部暗一階，所以上色後有層次）。
/// </summary>
public static class CombatUiSprites
{
    private const int Size = 128;

    private static Sprite shield;
    private static Sprite arrowDown;
    private static Sprite disc;
    private static Sprite reroll;
    private static Sprite doubleChevron;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        shield = null;
        arrowDown = null;
        disc = null;
        reroll = null;
        doubleChevron = null;
    }

    /// <summary>轉一圈的箭頭（重抽）</summary>
    public static Sprite Reroll => reroll != null ? reroll : reroll = BuildReroll();

    /// <summary>往上的雙箭頭（加倍）</summary>
    public static Sprite DoubleChevron => doubleChevron != null ? doubleChevron : doubleChevron = BuildDoubleChevron();

    private static Sprite BuildReroll()
    {
        // 缺口在右上的圓弧，缺口順時針端接一個三角形箭頭
        const int steps = 32;
        Vector2 center = new Vector2(0.5f, 0.47f);
        Vector2[] arc = new Vector2[(steps + 1) * 2];
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Deg2Rad * Mathf.Lerp(95f, 395f, i / (float)steps);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            arc[i] = center + dir * 0.40f;
            arc[arc.Length - 1 - i] = center + dir * 0.25f;
        }

        Vector2[] head =
        {
            center + new Vector2(0.10f, 0.325f), center + new Vector2(-0.07f, 0.50f), center + new Vector2(-0.07f, 0.15f)
        };
        return BuildSprite("RerollRuntime", new[] { arc, head });
    }

    private static Sprite BuildDoubleChevron()
    {
        Vector2[][] parts = new Vector2[2][];
        for (int i = 0; i < 2; i++)
        {
            float y = i * 0.36f;
            parts[i] = new[]
            {
                new Vector2(0.12f, 0.20f + y), new Vector2(0.50f, 0.52f + y), new Vector2(0.88f, 0.20f + y),
                new Vector2(0.88f, 0.04f + y), new Vector2(0.50f, 0.34f + y), new Vector2(0.12f, 0.04f + y)
            };
        }

        return BuildSprite("DoubleChevronRuntime", parts);
    }

    // 好幾塊多邊形合成一張白色圖示
    private static Sprite BuildSprite(string spriteName, Vector2[][] parts)
    {
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[Size * Size];
        const float step = 1f / (3f * Size);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int hits = 0;
                for (int sy = -1; sy <= 1; sy++)
                {
                    for (int sx = -1; sx <= 1; sx++)
                    {
                        Vector2 p = new Vector2((x + 0.5f) / Size + sx * step, (y + 0.5f) / Size + sy * step);
                        for (int k = 0; k < parts.Length; k++)
                        {
                            if (!Inside(p, parts[k]))
                                continue;
                            hits++;
                            break;
                        }
                    }
                }

                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 9));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
    }

    /// <summary>盾牌（上寬下尖），邊框較暗、內部較亮</summary>
    public static Sprite Shield => shield != null ? shield : shield = BuildShield();

    /// <summary>朝下的箭頭，標示目前選取的敵人</summary>
    public static Sprite ArrowDown => arrowDown != null ? arrowDown : arrowDown = BuildArrowDown();

    /// <summary>實心圓</summary>
    public static Sprite Disc
    {
        get
        {
            if (disc != null)
                return disc;

            Vector2[] ring = new Vector2[48];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / ring.Length;
                ring[i] = new Vector2(0.5f + 0.49f * Mathf.Cos(angle), 0.5f + 0.49f * Mathf.Sin(angle));
            }

            return disc = BuildSprite("DiscRuntime", ring, ring);
        }
    }

    private static Sprite BuildShield()
    {
        Vector2[] outer =
        {
            new Vector2(0.14f, 0.90f), new Vector2(0.50f, 0.97f), new Vector2(0.86f, 0.90f),
            new Vector2(0.86f, 0.52f), new Vector2(0.50f, 0.05f), new Vector2(0.14f, 0.52f)
        };

        // 內部 = 外框往中心縮小，兩者之間就是邊框
        Vector2[] inner = new Vector2[outer.Length];
        Vector2 center = new Vector2(0.5f, 0.55f);
        for (int i = 0; i < outer.Length; i++)
            inner[i] = center + (outer[i] - center) * 0.78f;

        return BuildSprite("ShieldRuntime", outer, inner);
    }

    private static Sprite BuildArrowDown()
    {
        Vector2[] outer =
        {
            new Vector2(0.34f, 0.97f), new Vector2(0.66f, 0.97f), new Vector2(0.66f, 0.54f),
            new Vector2(0.95f, 0.54f), new Vector2(0.50f, 0.03f), new Vector2(0.05f, 0.54f), new Vector2(0.34f, 0.54f)
        };
        Vector2[] inner =
        {
            new Vector2(0.40f, 0.91f), new Vector2(0.60f, 0.91f), new Vector2(0.60f, 0.48f),
            new Vector2(0.82f, 0.48f), new Vector2(0.50f, 0.12f), new Vector2(0.18f, 0.48f), new Vector2(0.40f, 0.48f)
        };

        return BuildSprite("ArrowDownRuntime", outer, inner, 40f);
    }

    private static Sprite BuildSprite(string spriteName, Vector2[] outer, Vector2[] inner, float borderGray = 150f)
    {
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] pixels = new Color32[Size * Size];
        const float step = 1f / (3f * Size);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float cx = (x + 0.5f) / Size;
                float cy = (y + 0.5f) / Size;

                // 3 x 3 取樣讓斜邊平滑
                float outerCover = 0f;
                float innerCover = 0f;
                for (int sy = -1; sy <= 1; sy++)
                {
                    for (int sx = -1; sx <= 1; sx++)
                    {
                        Vector2 p = new Vector2(cx + sx * step, cy + sy * step);
                        if (Inside(p, outer))
                            outerCover += 1f / 9f;
                        if (Inside(p, inner))
                            innerCover += 1f / 9f;
                    }
                }

                // 內部亮（255）、邊框暗
                byte gray = (byte)Mathf.RoundToInt(Mathf.Lerp(borderGray, 255f, innerCover / Mathf.Max(0.0001f, outerCover)));
                pixels[y * Size + x] = new Color32(gray, gray, gray, (byte)Mathf.RoundToInt(outerCover * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
    }

    private static bool Inside(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if (((polygon[i].y > point.y) != (polygon[j].y > point.y)) &&
                (point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x))
                inside = !inside;
        }

        return inside;
    }
}
