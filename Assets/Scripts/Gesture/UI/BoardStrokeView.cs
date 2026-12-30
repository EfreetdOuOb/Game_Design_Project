using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 法陣上畫出來的東西：線、連到的點的外框、順序編號、技能名稱牌。
/// 每格看 <see cref="ui_thread"/> 目前連了哪些點來畫，放開線後自然什麼都不剩。由 ui_thread 自動掛上。
/// </summary>
public class BoardStrokeView : MonoBehaviour
{
    private const float Gap = 6f;
    private const float PlateDrop = 70f;
    private const float PlateWidth = 98f;
    private const float PlateHeight = 40f;

    private static readonly Color32 Red = new Color32(0xDB, 0x4A, 0x31, 0xFF);
    private static readonly Color32 RedEdge = new Color32(0x4E, 0x10, 0x16, 0xFF);
    private static readonly Color32 Blue = new Color32(0x40, 0x88, 0xD4, 0xFF);
    private static readonly Color32 BlueEdge = new Color32(0x11, 0x2C, 0x5E, 0xFF);
    private static readonly Color32 Rejected = new Color32(0x8B, 0x81, 0x72, 0xFF);
    private static readonly Color32 RejectedEdge = new Color32(0x3A, 0x35, 0x2E, 0xFF);
    private static readonly Color32 Cream = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    private static readonly Color32 Brown = new Color32(0x2A, 0x10, 0x06, 0xFF);
    private static readonly Color32 Copper = new Color32(0xD9, 0xA4, 0x5F, 0xFF);
    private static readonly Color32 PlateFrame = new Color32(0x5A, 0x3C, 0x1C, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    private class Plate
    {
        public int pointId;
        public RectTransform root;
        public UiShape shape;
        public Text text;
        public Graphic point;
        public string shown;
    }

    private ui_thread input;
    private GestureActionRouter router;
    private RectTransform lineLayer;
    private RectTransform topLayer;
    private readonly List<UiShape> strokes = new List<UiShape>();
    private readonly List<UiShape> badges = new List<UiShape>();
    private readonly Plate[] plates = new Plate[GesturePointRegistry.MaxSkillSlots];
    private int usedStrokes;
    private int drawnHash;

    public void Bind(ui_thread owner, GestureActionRouter actionRouter)
    {
        input = owner;
        router = actionRouter;

        // 線和外框墊在點位圖示下面、點位底框上面；編號和名稱牌在最上面
        int firstPoint = transform.childCount;
        foreach (sta point in GetComponentsInChildren<sta>(true))
        {
            if (point.transform.parent == transform)
                firstPoint = Mathf.Min(firstPoint, point.transform.GetSiblingIndex());
        }

        lineLayer = CreateLayer("StrokeLines");
        lineLayer.SetSiblingIndex(firstPoint);
        topLayer = CreateLayer("StrokeTop");
    }

    private void LateUpdate()
    {
        if (input == null)
            return;

        UpdatePlates();

        IReadOnlyList<RectTransform> points = input.SelectedPoints;
        int hash = points.Count;
        for (int i = 0; i < points.Count; i++)
            hash = hash * 31 + points[i].GetInstanceID();
        hash = hash * 31 + (input.CursorPoint.HasValue ? input.CursorPoint.Value.GetHashCode() : 0);
        hash = hash * 31 + (input.CursorRejected ? 1 : 0);

        if (hash == drawnHash)
            return;

        drawnHash = hash;
        Redraw(points);
    }

    private void Redraw(IReadOnlyList<RectTransform> points)
    {
        usedStrokes = 0;
        int middle = -1;
        for (int i = 0; i < points.Count && middle < 0; i++)
        {
            if (input.pointRegistry != null && input.pointRegistry.IsMiddlePoint(points[i]))
                middle = i;
        }

        for (int i = 1; i < points.Count; i++)
        {
            bool after = middle >= 0 && i - 1 >= middle;
            Vector2 a = Center(points[i - 1]);
            Vector2 b = Center(points[i]);
            Vector2 dir = (b - a).normalized;
            Segment(a + dir * (Radius(points[i - 1]) + Gap), b - dir * (Radius(points[i]) + Gap),
                after ? BlueEdge : RedEdge, after ? Blue : Red);
        }

        if (input.CursorPoint.HasValue && points.Count > 0)
        {
            RectTransform last = points[points.Count - 1];
            Vector2 a = Center(last);
            Vector2 b = input.CursorPoint.Value;
            if (Vector2.Distance(a, b) > Radius(last) + Gap)
            {
                bool after = middle >= 0;
                Color32 edge = input.CursorRejected ? RejectedEdge : after ? BlueEdge : RedEdge;
                Color32 core = input.CursorRejected ? Rejected : after ? Blue : Red;
                Segment(a + (b - a).normalized * (Radius(last) + Gap), b, edge, core);
                NextStroke().Set(UiShape.Circle(13f, b, 24), new UiShape.Band(edge, 3f), new UiShape.Band(Cream));
            }
        }

        for (int i = 0; i < points.Count; i++)
        {
            Color32 ring = Red;
            Color32 ringEdge = RedEdge;
            if (i == middle)
            {
                ring = Cream;
                ringEdge = Brown;
            }
            else if (middle >= 0 && i > middle)
            {
                ring = Blue;
                ringEdge = BlueEdge;
            }

            // 描邊 16、外圈 10：兩側各露 3 的深色
            NextStroke().Set(UiShape.Circle(Radius(points[i]) + 11f, Center(points[i])),
                new UiShape.Band(ringEdge, 3f), new UiShape.Band(ring, 10f),
                new UiShape.Band(ringEdge, 3f), new UiShape.Band(Clear));
        }

        for (int i = usedStrokes; i < strokes.Count; i++)
            strokes[i].gameObject.SetActive(false);

        DrawBadges(points);
    }

    private void Segment(Vector2 from, Vector2 to, Color32 edge, Color32 core)
    {
        NextStroke().Set(UiShape.Taper(from, to, 34f, 17f), new UiShape.Band(edge));
        NextStroke().Set(UiShape.Taper(from, to, 27f, 11f), new UiShape.Band(core));
    }

    private UiShape NextStroke()
    {
        if (usedStrokes == strokes.Count)
            strokes.Add(UiShape.Create("Stroke", lineLayer));

        UiShape shape = strokes[usedStrokes++];
        shape.gameObject.SetActive(true);
        return shape;
    }

    private void DrawBadges(IReadOnlyList<RectTransform> points)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if (i == badges.Count)
            {
                UiShape badge = UiShape.Create("OrderBadge", topLayer);
                badge.Set(UiShape.Circle(22.5f, Vector2.zero, 32),
                    new UiShape.Band(Copper, 3.5f), new UiShape.Band(Brown));
                CreateText(badge.rectTransform, 26).text = (i + 1).ToString();
                badges.Add(badge);
            }

            badges[i].gameObject.SetActive(true);
            badges[i].rectTransform.anchoredPosition = Center(points[i]) + Vector2.one * Radius(points[i]) * 0.76f;
            badges[i].transform.SetAsLastSibling();
        }

        for (int i = points.Count; i < badges.Count; i++)
            badges[i].gameObject.SetActive(false);
    }

    // 技能格下緣的名稱牌，跟著目前抽到的技能換
    private void UpdatePlates()
    {
        if (router == null || input.pointRegistry == null)
            return;

        var shown = router.ShownSkills;
        for (int i = 0; i < plates.Length; i++)
        {
            int pointId = input.pointRegistry.PointOfSlot(i);
            RectTransform point = pointId > 0 ? input.pointRegistry.GetPointTransformById(pointId) : null;

            // 這一格換了點（角落改回攻擊、或新的一局選了別的角落）：舊牌子丟掉
            Plate plate = plates[i];
            if (plate != null && plate.pointId != pointId)
            {
                plate.point.raycastPadding = Vector4.zero;
                Destroy(plate.root.gameObject);
                plate = plates[i] = null;
            }

            if (point == null)
                continue;

            SkillDefinition skill = shown != null && i < shown.Count ? CombatCatalog.FindSkill(shown[i]) : null;
            string label = skill != null ? skill.displayName : string.Empty;

            if (plate == null)
            {
                plate = plates[i] = CreatePlate(point);
                plate.pointId = pointId;
            }

            if (plate.shown == label)
                continue;

            plate.shown = label;
            plate.root.gameObject.SetActive(label.Length > 0);
            // 按在牌子上也要連得到點：把點位的感應範圍往下延伸到牌子底
            float below = label.Length > 0 ? PlateDrop + PlateHeight * 0.5f - point.rect.height * 0.5f : 0f;
            plate.point.raycastPadding = new Vector4(0f, -below, 0f, 0f);
            if (label.Length == 0)
                continue;

            plate.text.text = label;
            float width = Mathf.Max(PlateWidth, plate.text.preferredWidth + 34f);
            plate.shape.Set(UiShape.Hexagon(width, PlateHeight, 14f, 4f),
                new UiShape.Band(PlateFrame, 2f), new UiShape.Band(Copper, 3f), new UiShape.Band(Brown));
        }
    }

    private Plate CreatePlate(RectTransform point)
    {
        UiShape shape = UiShape.Create("SkillPlate", topLayer);
        shape.rectTransform.anchoredPosition = Center(point) + Vector2.down * PlateDrop;
        shape.gameObject.AddComponent<UiSoftShadow>();
        shape.transform.SetAsFirstSibling();
        return new Plate
        {
            root = shape.rectTransform,
            shape = shape,
            text = CreateText(shape.rectTransform, 26),
            point = point.GetComponent<Graphic>(),
        };
    }

    private Vector2 Center(RectTransform point)
    {
        return transform.InverseTransformPoint(point.TransformPoint(point.rect.center));
    }

    private static float Radius(RectTransform point)
    {
        return point.rect.width * 0.5f * point.localScale.x;
    }

    // 蓋滿整個法陣的空層，子物件的座標就等於法陣的本地座標
    private RectTransform CreateLayer(string layerName)
    {
        GameObject go = new GameObject(layerName, typeof(RectTransform));
        go.layer = gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.sizeDelta = Vector2.zero;
        rect.localPosition = Vector3.zero;
        return rect;
    }

    private static Text CreateText(RectTransform parent, int size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(PlateWidth, PlateHeight);

        Text text = go.GetComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = Cream;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
