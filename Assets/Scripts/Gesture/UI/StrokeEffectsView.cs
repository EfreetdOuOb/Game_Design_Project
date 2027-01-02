using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 連到一個點時的短動態：點彈一下、圈由大縮到定位、新的線段閃亮、踩中光點多一道金光、中心擴散波紋。
/// 只疊在上面看，不擋操作、不改規則；點被退回或這一筆結束就跟著消失。由 ui_thread 自動掛上。
/// </summary>
public class StrokeEffectsView : MonoBehaviour
{
    private const float Quick = 0.15f;
    private const float RippleSeconds = 0.2f;
    private const float PopScale = 0.18f;

    private static readonly Color32 Cream = new Color32(0xFF, 0xF4, 0xDC, 0xFF);
    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 Blue = new Color32(0x8C, 0xC6, 0xFF, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    // 正在彈的點原本的大小
    private static readonly Dictionary<RectTransform, Vector3> popping = new Dictionary<RectTransform, Vector3>();

    /// <summary>點位的半徑。彈跳中的點回傳原本的大小，連線判定和畫線不受動畫影響。</summary>
    public static float Radius(RectTransform point)
    {
        float scale = popping.TryGetValue(point, out Vector3 home) ? home.x : point.localScale.x;
        return point.rect.width * 0.5f * scale;
    }

    private class Effect
    {
        public int index;
        public RectTransform point;
        public RectTransform from;
        public bool light;
        public bool middle;
        public float start;
    }

    private ui_thread input;
    private RectTransform layer;
    private readonly List<Effect> effects = new List<Effect>();
    private readonly List<UiShape> shapes = new List<UiShape>();
    private int used;

    public void Bind(ui_thread owner)
    {
        input = owner;
        input.PointLinked += HandleLinked;

        GameObject go = new GameObject("StrokeEffects", typeof(RectTransform));
        go.layer = gameObject.layer;
        layer = (RectTransform)go.transform;
        layer.SetParent(transform, false);
        layer.sizeDelta = Vector2.zero;
        layer.localPosition = Vector3.zero;

        // 蓋在點位圖示上面、順序編號和名稱牌下面
        Transform marks = transform.Find("StrokeMarks");
        if (marks != null)
            layer.SetSiblingIndex(marks.GetSiblingIndex());
    }

    private void HandleLinked(RectTransform point, bool light)
    {
        IReadOnlyList<RectTransform> points = input.SelectedPoints;
        int index = points.Count - 1;
        effects.Add(new Effect
        {
            index = index,
            point = point,
            from = index > 0 ? points[index - 1] : null,
            light = light,
            middle = input.pointRegistry != null && input.pointRegistry.IsMiddlePoint(point),
            start = Time.unscaledTime
        });

        if (!popping.ContainsKey(point))
            popping[point] = point.localScale;
    }

    private void LateUpdate()
    {
        if (input == null || (effects.Count == 0 && used == 0))
            return;

        used = 0;
        IReadOnlyList<RectTransform> points = input.SelectedPoints;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            Effect effect = effects[i];
            float age = Time.unscaledTime - effect.start;
            float life = effect.middle || effect.light ? RippleSeconds : Quick;
            bool linked = effect.index < points.Count && points[effect.index] == effect.point;
            if (!linked || age >= life)
            {
                Restore(effect.point);
                effects.RemoveAt(i);
                continue;
            }

            Draw(effect, Mathf.Clamp01(age / Quick), age / life);
        }

        for (int i = used; i < shapes.Count; i++)
            shapes[i].gameObject.SetActive(false);
    }

    private void Draw(Effect effect, float t, float slow)
    {
        // 點彈一下
        if (popping.TryGetValue(effect.point, out Vector3 home))
            effect.point.localScale = home * (1f + PopScale * Mathf.Sin(t * Mathf.PI));

        Vector2 center = Center(effect.point);
        float radius = Radius(effect.point);

        // 新的線段閃亮
        if (effect.from != null && t < 1f)
        {
            Vector2 a = Center(effect.from);
            Vector2 dir = (center - a).normalized;
            Next().Set(UiShape.Taper(a + dir * Radius(effect.from), center - dir * radius, 40f, 24f),
                new UiShape.Band(Fade(Cream, 0.85f * (1f - t))));
        }

        // 圈由大縮到定位（定位的圈在 BoardStrokeView，半徑 + 11）
        if (t < 1f)
            Ring(center, radius + 11f + 38f * (1f - t) * (1f - t), 7f, Fade(Cream, 0.95f - 0.5f * t));

        if (effect.light)
        {
            Next().Set(UiShape.Circle(radius * (1.1f + 0.7f * slow), center), new UiShape.Band(Fade(Gold, 0.7f * (1f - slow))));
            Ring(center, radius + 20f + 70f * slow, 12f, Fade(Gold, 1f - slow));
        }

        if (effect.middle)
        {
            float spread = 1f - (1f - slow) * (1f - slow);
            Ring(center, radius + 200f * spread, 10f, Fade(Blue, 0.9f * (1f - slow)));
        }
    }

    private void Ring(Vector2 center, float radius, float width, Color32 tint)
    {
        Next().Set(UiShape.Circle(radius, center), new UiShape.Band(tint, width), new UiShape.Band(Clear));
    }

    private UiShape Next()
    {
        if (used == shapes.Count)
            shapes.Add(UiShape.Create("Effect", layer));

        UiShape shape = shapes[used++];
        shape.gameObject.SetActive(true);
        return shape;
    }

    private static Color32 Fade(Color32 color, float alpha)
    {
        color.a = (byte)(Mathf.Clamp01(alpha) * 255f);
        return color;
    }

    private static void Restore(RectTransform point)
    {
        if (point != null && popping.TryGetValue(point, out Vector3 home))
            point.localScale = home;
        popping.Remove(point);
    }

    private Vector2 Center(RectTransform point)
    {
        return transform.InverseTransformPoint(point.TransformPoint(point.rect.center));
    }

    // 戰鬥畫面關掉時動畫停在半路，大小要還回去
    private void OnDisable()
    {
        foreach (Effect effect in effects)
            Restore(effect.point);
        effects.Clear();
        foreach (UiShape shape in shapes)
            shape.gameObject.SetActive(false);
        used = 0;
    }

    private void OnDestroy()
    {
        if (input != null)
            input.PointLinked -= HandleLinked;
    }
}
