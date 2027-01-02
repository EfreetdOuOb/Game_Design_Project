using UnityEngine;

/// <summary>
/// 敵人血條旁的干擾圖示：圓框照意圖框的畫法，平常是古銅圈，預告中變紅橘。
/// 圖樣全部由程式畫，半徑 16（<see cref="EnemyHudView"/> 的單位）。
/// </summary>
public static class InterferenceIcon
{
    public const float Radius = 16f;

    private static readonly Color32 Dark = UiPaint.Hex(0x170F2E);
    private static readonly Color32 ShadowInk = UiPaint.Hex(0x120C2B, 0.34f);
    private static readonly Color32 Bronze = UiPaint.Hex(0xD9A45F);
    private static readonly Color32 BronzeDeep = UiPaint.Hex(0x5A3C1C);
    private static readonly Color32 PlateFill = UiPaint.Hex(0x2A1006);
    private static readonly Color32 Cream = UiPaint.Hex(0xF7E6CC);
    private static readonly Color32 Muted = UiPaint.Hex(0xC9B496);
    private static readonly Color32 Gold = UiPaint.Hex(0xF2D566);
    private static readonly Color32 GoldDim = UiPaint.Hex(0xD9B84A);
    private static readonly Color32 Orange = UiPaint.Hex(0xFF9F4A);
    private static readonly Color32 LitDeep = UiPaint.Hex(0x8A2A1A);
    private static readonly Color32 LitFill = UiPaint.Hex(0x8E2318);

    public static void Draw(UiPaint p, BoardInterference.Kind kind, bool lit)
    {
        Color32 ink = lit ? Cream : Muted;
        Color32 fill = lit ? LitFill : PlateFill;

        p.Disc(ShadowInk, new Vector2(1.5f, -3f), Radius);
        p.Disc(Dark, Vector2.zero, Radius);
        p.Disc(lit ? LitDeep : BronzeDeep, Vector2.zero, Radius - 1.2f);
        p.Disc(lit ? Orange : Bronze, Vector2.zero, Radius - 2.4f);
        p.Disc(fill, Vector2.zero, Radius - 4.4f);

        switch (kind)
        {
            case BoardInterference.Kind.Seal:
                DrawSeal(p, ink);
                break;
            case BoardInterference.Kind.Wall:
                DrawWall(p, ink);
                break;
            case BoardInterference.Kind.LightMove:
                DrawLightMove(p, ink, lit);
                break;
            default:
                DrawBomb(p, ink, lit, fill);
                break;
        }
    }

    // 圈裡打叉，跟法陣上被封的點同一個樣子
    private static void DrawSeal(UiPaint p, Color32 ink)
    {
        p.Line(ink, 2.4f, UiPaint.Arc(Vector2.zero, 7.2f, 0f, 360f), true);
        p.Line(ink, 2.8f, new[] { new Vector2(-3.6f, -3.6f), new Vector2(3.6f, 3.6f) });
        p.Line(ink, 2.8f, new[] { new Vector2(-3.6f, 3.6f), new Vector2(3.6f, -3.6f) });
    }

    // 三排磚
    private static void DrawWall(UiPaint p, Color32 ink)
    {
        Brick(p, ink, -7.5f, 3f, 7f);
        Brick(p, ink, 0.5f, 3f, 7f);
        Brick(p, ink, -7.5f, -1.8f, 3f);
        Brick(p, ink, -3.5f, -1.8f, 7f);
        Brick(p, ink, 4.5f, -1.8f, 3f);
        Brick(p, ink, -7.5f, -6.6f, 7f);
        Brick(p, ink, 0.5f, -6.6f, 7f);
    }

    private static void Brick(UiPaint p, Color32 ink, float x, float y, float width)
    {
        const float height = 3.8f;
        p.Fill(ink, new[]
        {
            new Vector2(x, y), new Vector2(x + width, y),
            new Vector2(x + width, y + height), new Vector2(x, y + height)
        });
    }

    // 金色光點移到右上的虛線圈
    private static void DrawLightMove(UiPaint p, Color32 ink, bool lit)
    {
        Vector2 c = new Vector2(-3.6f, -3.2f);
        p.Fill(lit ? Gold : GoldDim, new[]
        {
            c + new Vector2(0f, 5.8f), c + new Vector2(1.6f, 1.6f), c + new Vector2(5.8f, 0f), c + new Vector2(1.6f, -1.6f),
            c + new Vector2(0f, -5.8f), c + new Vector2(-1.6f, -1.6f), c + new Vector2(-5.8f, 0f), c + new Vector2(-1.6f, 1.6f)
        });

        Vector2 d = new Vector2(4f, 3.6f);
        for (int i = 0; i < 6; i++)
            p.Line(ink, 1.6f, UiPaint.Arc(d, 4.2f, i * 60f, i * 60f + 34f), false);
    }

    private static void DrawBomb(UiPaint p, Color32 ink, bool lit, Color32 fill)
    {
        Vector2 c = new Vector2(-1.4f, -1.6f);
        p.Disc(ink, c, 6.4f);
        p.Line(ink, 3.6f, new[] { c + new Vector2(3f, 3f), c + new Vector2(5.6f, 5.6f) }, false, false);
        p.Line(ink, 1.5f, new[] { c + new Vector2(5.4f, 5.4f), c + new Vector2(7.4f, 8f), c + new Vector2(9f, 7.4f) });
        p.Disc(lit ? Gold : Orange, c + new Vector2(9.4f, 7.2f), 2f);
        p.Disc(fill, c + new Vector2(-2.2f, 2.2f), 1.5f);
    }
}
