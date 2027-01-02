using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 法陣上畫出來的東西：線、連到的點的外框、順序編號、技能名稱牌、光點的金框和小牌，以及六個流派動作的標示。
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
    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 Venom = new Color32(0x9F, 0xD4, 0x3A, 0xFF);
    private static readonly Color32 VenomEdge = new Color32(0x1F, 0x3A, 0x0C, 0xFF);
    private static readonly Color32 Break = new Color32(0xE8, 0x4F, 0xC6, 0xFF);
    private static readonly Color32 BreakEdge = new Color32(0x3C, 0x0A, 0x34, 0xFF);
    private static readonly Color32 LoopFill = new Color32(0x4F, 0x9B, 0xE8, 0x52);
    private static readonly Color32 ShieldInk = new Color32(0xBF, 0xE0, 0xFF, 0xFF);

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
    // 只放玩家這一筆（線和連到的外框），教學時可以單獨提到暗幕上面
    private RectTransform strokeLayer;
    private RectTransform topLayer;
    private readonly List<UiShape> strokes = new List<UiShape>();
    private readonly List<UiShape> badges = new List<UiShape>();
    private readonly Plate[] plates = new Plate[GesturePointRegistry.MaxSkillSlots];
    private int usedStrokes;
    private int drawnHash;
    private LightPoint lightPoint;
    private UiShape lightRing;
    private UiShape lightBadge;
    private Text lightText;
    private int drawnLight;
    // 破綻圈
    private readonly List<UiShape> ringParts = new List<UiShape>();
    private int usedRingParts;
    private int drawnRing;
    private RectTransform ringLayer;
    // 流派動作的標示
    private RectTransform markLayer;
    private RectTransform labelLayer;
    private readonly List<Vector2> stars = new List<Vector2>();
    // 「護盾 +N」能放的位置：中心和外圈點之間的空檔
    private static readonly Vector2[] LoopLabelSpots =
    {
        new Vector2(0f, 165f), new Vector2(0f, -165f), new Vector2(165f, 165f), new Vector2(-165f, 165f),
        new Vector2(165f, -165f), new Vector2(-165f, -165f), new Vector2(170f, 0f), new Vector2(-170f, 0f)
    };
    private RectTransform oldLayer;
    private UiEvenOddFill loopFill;
    private readonly List<UiShape> marks = new List<UiShape>();
    private readonly List<Text> labels = new List<Text>();
    private readonly List<UiShape> oldDashes = new List<UiShape>();
    // 場上會看上回合舊線的技能在哪些點
    private readonly List<int> trailPoints = new List<int>();
    private int usedMarks;
    private int usedLabels;
    private int drawnOld;
    private UiShape earlier;
    private UiShape later;
    private Text lightNote;
    // 移光：對面那個點的虛線框
    private RectTransform destinationFrame;

    public void Bind(ui_thread owner, GestureActionRouter actionRouter, LightPoint light)
    {
        input = owner;
        router = actionRouter;
        lightPoint = light;

        // 線和外框墊在點位圖示下面、點位底框上面；編號和名稱牌在最上面
        int firstPoint = transform.childCount;
        foreach (sta point in GetComponentsInChildren<sta>(true))
        {
            if (point.transform.parent == transform)
                firstPoint = Mathf.Min(firstPoint, point.transform.GetSiblingIndex());
        }

        // 由下往上：圍起來的藍色範圍、上回合的舊線、這一筆的線
        loopFill = UiEvenOddFill.Create("LoopFill", transform);
        loopFill.color = LoopFill;
        loopFill.transform.SetSiblingIndex(firstPoint);
        oldLayer = CreateLayer("OldLines");
        oldLayer.SetSiblingIndex(firstPoint + 1);
        lineLayer = CreateLayer("StrokeLines");
        lineLayer.SetSiblingIndex(firstPoint + 2);
        strokeLayer = CreateLayer("Stroke");
        strokeLayer.SetParent(lineLayer, false);
        markLayer = CreateLayer("StrokeMarks");
        topLayer = CreateLayer("StrokeTop");
        // 名稱牌永遠插在最前面、編號和小牌接在後面，所以圈剛好夾在中間：
        // 蓋住名稱牌（缺口朝下才看得到），不蓋住順序編號
        ringLayer = CreateLayer("ExposeRing");
        ringLayer.SetParent(topLayer, false);
        labelLayer = CreateLayer("StrokeLabels");
    }

    /// <summary>教學畫線時，線要在暗幕上面、從頭到尾看得清楚</summary>
    public void LiftStroke(bool lift)
    {
        if (strokeLayer == null)
            return;

        Canvas canvas = strokeLayer.GetComponent<Canvas>();
        if (canvas == null)
        {
            if (!lift)
                return;

            canvas = strokeLayer.gameObject.AddComponent<Canvas>();
        }

        canvas.overrideSorting = lift;
        // 教學高亮是 500
        canvas.sortingOrder = lift ? 501 : 0;
    }

    private void LateUpdate()
    {
        if (input == null)
            return;

        UpdatePlates();
        UpdateLightPoint();
        UpdateExposeRing();
        UpdateOldLines();

        IReadOnlyList<RectTransform> points = input.SelectedPoints;
        int hash = points.Count;
        for (int i = 0; i < points.Count; i++)
            hash = hash * 31 + points[i].GetInstanceID();
        hash = hash * 31 + (input.CursorPoint.HasValue ? input.CursorPoint.Value.GetHashCode() : 0);
        hash = hash * 31 + (input.CursorRejected ? 1 : 0);
        hash = hash * 31 + input.StrokeVersion;

        if (hash == drawnHash)
            return;

        drawnHash = hash;
        Redraw(points);
    }

    private void Redraw(IReadOnlyList<RectTransform> points)
    {
        usedStrokes = 0;
        usedMarks = 0;
        usedLabels = 0;
        stars.Clear();
        GestureResult gesture = input.LastGesture;
        bool[] middle = new bool[points.Count];
        bool[] blue = new bool[points.Count];
        int visits = 0;
        for (int i = 0; i < points.Count; i++)
        {
            middle[i] = input.pointRegistry != null && input.pointRegistry.IsMiddlePoint(points[i]);
            if (middle[i])
                visits++;
            blue[i] = visits % 2 == 1;
        }

        for (int i = 1; i < points.Count; i++)
        {
            Vector2 a = Center(points[i - 1]);
            Vector2 b = Center(points[i]);
            Vector2 dir = (b - a).normalized;
            Segment(a + dir * (Radius(points[i - 1]) + Gap), b - dir * (Radius(points[i]) + Gap),
                blue[i - 1] ? BlueEdge : RedEdge, blue[i - 1] ? Blue : Red);
        }

        if (input.CursorPoint.HasValue && points.Count > 0)
        {
            RectTransform last = points[points.Count - 1];
            Vector2 a = Center(last);
            Vector2 b = input.CursorPoint.Value;
            if (Vector2.Distance(a, b) > Radius(last) + Gap)
            {
                bool after = blue[points.Count - 1];
                Color32 edge = input.CursorRejected ? RejectedEdge : after ? BlueEdge : RedEdge;
                Color32 core = input.CursorRejected ? Rejected : after ? Blue : Red;
                Segment(a + (b - a).normalized * (Radius(last) + Gap), b, edge, core);
                NextStroke().Set(UiShape.Circle(13f, b, 24), new UiShape.Band(edge, 3f), new UiShape.Band(Cream));
            }
        }

        for (int i = 0; i < points.Count; i++)
        {
            Color32 ring = middle[i] ? Cream : blue[i] ? Blue : Red;
            Color32 ringEdge = middle[i] ? Brown : blue[i] ? BlueEdge : RedEdge;

            // 描邊 16、外圈 10：兩側各露 3 的深色
            NextStroke().Set(UiShape.Circle(Radius(points[i]) + 11f, Center(points[i])),
                new UiShape.Band(ringEdge, 3f), new UiShape.Band(ring, 10f),
                new UiShape.Band(ringEdge, 3f), new UiShape.Band(Clear));
        }

        for (int i = usedStrokes; i < strokes.Count; i++)
            strokes[i].gameObject.SetActive(false);

        DrawBadges(points, gesture);
        DrawStyleMarks(points, gesture);

        for (int i = usedMarks; i < marks.Count; i++)
            marks[i].gameObject.SetActive(false);
        for (int i = usedLabels; i < labels.Count; i++)
            labels[i].gameObject.SetActive(false);
    }

    private void DrawStyleMarks(IReadOnlyList<RectTransform> points, GestureResult gesture)
    {
        List<Vector2> loop = new List<Vector2>();
        if (gesture == null || gesture.pointSnapshots.Count != points.Count)
        {
            loopFill.Set(loop);
            return;
        }

        int replays = 0;
        for (int i = 0; i < points.Count; i++)
        {
            GesturePointSnapshot snap = gesture.pointSnapshots[i];
            Vector2 center = Center(points[i]);
            float radius = Radius(points[i]);

            if (snap.secondCenter)
            {
                NextMark().Set(UiShape.Circle(radius + 23f, center),
                    new UiShape.Band(Brown, 2f), new UiShape.Band(Cream, 6f),
                    new UiShape.Band(Brown, 2f), new UiShape.Band(Clear));
            }

            // 破綻圈打中：寫上實際的倍數（疊到光點是 4 倍）
            if (snap.ringHit)
            {
                float times = 1f + StrokeRules.PointBonus(gesture, snap, i + 1, lightPoint);
                NextLabel(center + new Vector2(-radius - 36f, radius + 10f), "×" + times.ToString("0"), 46, Break);
            }

            if (i == 0)
                continue;

            Vector2 from = Center(points[i - 1]);
            if (snap.crossing)
            {
                for (int k = 1; k < i; k++)
                {
                    if (!TryCross(from, center, Center(points[k - 1]), Center(points[k]), out Vector2 at))
                        continue;

                    stars.Add(at);
                    Star(at, 30f, Gold, Brown);
                    NextLabel(at + new Vector2(-40f, 42f), "多打 1 下", 26, Gold);
                    break;
                }
            }

            if (snap.replay)
            {
                replays++;
                Vector2 replayAt = (from + center) * 0.5f;
                stars.Add(replayAt);
                Star(replayAt, 26f, Venom, VenomEdge);
            }
        }

        if (replays > 0)
            NextLabel(ReplayLabelSpot(), "毒引爆 " + replays + " 次", 26, Venom);

        if (gesture.pointSnapshots[points.Count - 1].closing)
        {
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < points.Count - 1; i++)
            {
                loop.Add(Center(points[i]));
                middle += Center(points[i]);
            }

            if (input.LastForecast != null)
                NextLabel(LoopLabelSpot(middle / loop.Count), "護盾 +" + input.LastForecast.loopShield, 40, ShieldInk);
        }

        loopFill.Set(loop);
    }

    // 離圍起來的中間最近、又不壓到星星的空檔
    private Vector2 LoopLabelSpot(Vector2 middle)
    {
        Vector2 best = LoopLabelSpots[0];
        float bestScore = float.MaxValue;
        foreach (Vector2 spot in LoopLabelSpots)
        {
            float score = Vector2.Distance(spot, middle);
            foreach (Vector2 star in stars)
            {
                if (Vector2.Distance(spot, star) < 110f)
                    score += 1000f;
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = spot;
            }
        }

        return best;
    }

    // 星星左右上下的位置裡，離所有點最遠的那一個（這時 stars 裡只有重走的星和交叉的星）
    private Vector2 ReplayLabelSpot()
    {
        Vector2[] offsets = { new Vector2(100f, 0f), new Vector2(-100f, 0f), new Vector2(0f, 48f), new Vector2(0f, -48f) };
        Vector2 best = stars[stars.Count - 1] + offsets[0];
        float bestRoom = float.MinValue;
        foreach (Vector2 star in stars)
        {
            foreach (Vector2 offset in offsets)
            {
                float room = float.MaxValue;
                foreach (GesturePointRegistry.PointRule rule in input.pointRegistry.GetAllRules())
                {
                    Vector2 away = star + offset - Center(rule.point);
                    // 字是橫的，左右要留比上下多
                    room = Mathf.Min(room, new Vector2(away.x * 0.6f, away.y).magnitude);
                }

                if (room > bestRoom)
                {
                    bestRoom = room;
                    best = star + offset;
                }
            }
        }

        return best;
    }

    private static bool TryCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 at)
    {
        at = default;
        if (!GestureBoardRules.SegmentsCross(a, b, c, d))
            return false;

        Vector2 r = b - a;
        Vector2 s = d - c;
        at = a + r * (((c.x - a.x) * s.y - (c.y - a.y) * s.x) / (r.x * s.y - r.y * s.x));
        return true;
    }

    private UiShape NextMark()
    {
        if (usedMarks == marks.Count)
            marks.Add(UiShape.Create("Mark", markLayer));

        UiShape shape = marks[usedMarks++];
        shape.gameObject.SetActive(true);
        shape.transform.SetAsLastSibling();
        return shape;
    }

    private void NextLabel(Vector2 position, string value, int size, Color32 tint)
    {
        if (usedLabels == labels.Count)
        {
            Text created = CreateText(labelLayer, size);
            Outline outline = created.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(0x1A, 0x0C, 0x06, 0xF0);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            labels.Add(created);
        }

        Text text = labels[usedLabels++];
        text.gameObject.SetActive(true);
        text.transform.SetAsLastSibling();
        text.fontSize = size;
        text.color = tint;
        text.text = value;
        text.rectTransform.anchoredPosition = position;
    }

    // 八角星：星形不是凸的，用兩個錯開 45 度的四角菱形疊出來
    private void Star(Vector2 center, float radius, Color32 fill, Color32 edge)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            float outer = radius + (pass == 0 ? 6f : 0f);
            float inner = outer * 0.28f;
            Color32 tint = pass == 0 ? edge : fill;
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                Vector2 along = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * outer * (k % 2 == 0 ? 1f : 0.78f);
                Vector2 side = new Vector2(-along.y, along.x).normalized * inner;
                NextMark().Set(new[] { center + along, center + side, center - along, center - side }, new UiShape.Band(tint));
            }
        }
    }

    // 破綻圈：缺 90 度的紫紅色圈，缺口兩端收成亮點，缺口外一個往裡指的箭頭；只在玩家回合顯示
    private void UpdateExposeRing()
    {
        ExposeRing ring = input.Ring;
        RectTransform point = null;
        if (ring != null && input.pointRegistry != null
            && (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn))
            point = input.pointRegistry.GetPointTransformById(ring.PointId);

        // 移光可能讓光點落在同一點：圈往外挪，不蓋住金圈
        bool outer = point != null && lightPoint != null && input.pointRegistry.GetPointId(point) ==
            (input.LastGesture != null && input.LastGesture.hasTransform && lightPoint.MovedPointId > 0
                ? lightPoint.MovedPointId : lightPoint.PointId);
        int state = point != null ? ring.PointId * 1000 + ring.GapPointId * 10 + (outer ? 1 : 0) : 0;
        if (state == drawnRing)
            return;

        drawnRing = state;
        usedRingParts = 0;
        if (point != null)
        {
            Vector2 center = Center(point);
            Vector2 gap = ring.GapDirection;
            float facing = Mathf.Atan2(gap.y, gap.x) * Mathf.Rad2Deg;
            float middle = Radius(point) + (outer ? 40f : 24f);
            float from = facing + ExposeRing.GapHalfAngle;
            float to = facing + 360f - ExposeRing.GapHalfAngle;
            Arc(center, middle, 20f, from - 2f, to + 2f, BreakEdge);
            Arc(center, middle, 12f, from, to, Break);

            foreach (float end in new[] { from, to })
            {
                Vector2 at = center + Angle(end) * middle;
                NextRingPart(ringLayer).Set(UiShape.Circle(12f, at, 24), new UiShape.Band(BreakEdge, 4f), new UiShape.Band(Cream));
            }

            // 箭頭：尖端在缺口上，往圓心指
            Vector2 side = new Vector2(-gap.y, gap.x);
            Vector2 tip = center + gap * (middle - 4f);
            Vector2 back = center + gap * (middle + 32f);
            NextRingPart(ringLayer).Set(new[] { tip - gap * 5f, back + side * 25f + gap * 3f, back - side * 25f + gap * 3f },
                new UiShape.Band(BreakEdge));
            NextRingPart(ringLayer).Set(new[] { tip + gap * 2f, back + side * 18f, back - side * 18f }, new UiShape.Band(Break));
        }

        for (int i = usedRingParts; i < ringParts.Count; i++)
            ringParts[i].gameObject.SetActive(false);
    }

    private static Vector2 Angle(float degrees)
    {
        return new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
    }

    // UiShape 只能畫凸多邊形，弧用一段一段的小梯形接起來（稍微重疊，接縫才看不出來）
    private void Arc(Vector2 center, float radius, float width, float from, float to, Color32 tint)
    {
        int count = Mathf.CeilToInt((to - from) / 9f);
        float step = (to - from) / count;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = Angle(from + step * i - (i > 0 ? 0.6f : 0f));
            Vector2 b = Angle(from + step * (i + 1));
            float inner = radius - width * 0.5f;
            float outer = radius + width * 0.5f;
            NextRingPart(lineLayer).Set(new[] { center + a * inner, center + a * outer, center + b * outer, center + b * inner },
                new UiShape.Band(tint));
        }
    }

    // 弧畫在點位圖示下面（不蓋住數值），缺口的端點和箭頭畫在上面
    private UiShape NextRingPart(RectTransform parent)
    {
        if (usedRingParts == ringParts.Count)
            ringParts.Add(UiShape.Create("RingPart", parent));

        UiShape shape = ringParts[usedRingParts++];
        shape.gameObject.SetActive(true);
        shape.transform.SetParent(parent, false);
        shape.transform.SetAsLastSibling();
        return shape;
    }

    // 上回合的舊線，玩家回合一直顯示：開放蝕毒動作時整條都畫；
    // 沒開放但場上有看舊線的技能（循跡）時，只畫碰到那個技能點的幾段
    private void UpdateOldLines()
    {
        ICollection<long> segments = input.LastTurnSegments;
        bool all = (StyleActions.Open & SkillArchetype.Venom) != 0;
        bool visible = segments != null && input.pointRegistry != null
            && (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
            && (all || trailPoints.Count > 0);

        int state = 0;
        if (visible)
        {
            state = segments.Count;
            state = state * 31 + (all ? 1 : 0);
            foreach (int pointId in trailPoints)
                state = state * 31 + pointId;

            foreach (long segment in segments)
                state = state * 31 + segment.GetHashCode();
        }

        if (state == drawnOld)
            return;

        drawnOld = state;
        int used = 0;
        if (visible)
        {
            foreach (long segment in segments)
            {
                int a1 = (int)(segment >> 32);
                int b1 = (int)(segment & 0xFFFFFFFF);
                if (!all && !trailPoints.Contains(a1) && !trailPoints.Contains(b1))
                    continue;

                RectTransform from = input.pointRegistry.GetPointTransformById(a1);
                RectTransform to = input.pointRegistry.GetPointTransformById(b1);
                if (from == null || to == null)
                    continue;

                Vector2 a = Center(from);
                Vector2 b = Center(to);
                Vector2 dir = (b - a).normalized;
                a += dir * (Radius(from) + Gap);
                float length = Vector2.Distance(a, b) - Radius(to) - Gap;
                for (float at = 0f; at < length; at += 34f)
                {
                    if (used == oldDashes.Count)
                        oldDashes.Add(UiShape.Create("Dash", oldLayer));

                    UiShape dash = oldDashes[used++];
                    dash.gameObject.SetActive(true);
                    dash.Set(UiShape.Taper(a + dir * at, a + dir * Mathf.Min(length, at + 20f), 13f, 13f),
                        new UiShape.Band(VenomEdge, 2.5f), new UiShape.Band(Venom));
                }
            }
        }

        for (int i = used; i < oldDashes.Count; i++)
            oldDashes[i].gameObject.SetActive(false);
    }

    private void Segment(Vector2 from, Vector2 to, Color32 edge, Color32 core)
    {
        NextStroke().Set(UiShape.Taper(from, to, 34f, 17f), new UiShape.Band(edge));
        NextStroke().Set(UiShape.Taper(from, to, 27f, 11f), new UiShape.Band(core));
    }

    private UiShape NextStroke()
    {
        if (usedStrokes == strokes.Count)
            strokes.Add(UiShape.Create("Stroke", strokeLayer));

        UiShape shape = strokes[usedStrokes++];
        shape.gameObject.SetActive(true);
        return shape;
    }

    private void DrawBadges(IReadOnlyList<RectTransform> points, GestureResult gesture)
    {
        List<RectTransform> at = new List<RectTransform>();
        List<string> texts = new List<string>();
        for (int i = 0; i < points.Count; i++)
        {
            // 連回起點不是新的一個順位（轉換的第二次過中心才算）
            int found = at.IndexOf(points[i]);
            if (found < 0)
            {
                at.Add(points[i]);
                texts.Add((i + 1).ToString());
            }
            else if (gesture != null && i < gesture.pointSnapshots.Count && gesture.pointSnapshots[i].secondCenter)
            {
                texts[found] += "・" + (i + 1);
            }
        }

        for (int i = 0; i < at.Count; i++)
        {
            if (i == badges.Count)
            {
                UiShape created = UiShape.Create("OrderBadge", topLayer);
                CreateText(created.rectTransform, 26);
                badges.Add(created);
            }

            UiShape badge = badges[i];
            badge.gameObject.SetActive(true);
            badge.GetComponentInChildren<Text>().text = texts[i];
            badge.Set(texts[i].Length > 2 ? UiShape.Hexagon(68f, 45f, 18f, 12f) : UiShape.Circle(22.5f, Vector2.zero, 32),
                new UiShape.Band(Copper, 3.5f), new UiShape.Band(Brown));
            badge.rectTransform.anchoredPosition = Center(at[i]) + Vector2.one * Radius(at[i]) * 0.76f;
            badge.transform.SetAsLastSibling();
        }

        for (int i = at.Count; i < badges.Count; i++)
            badges[i].gameObject.SetActive(false);
    }

    // 亮金外框加左上角的「第 N」小牌；只在玩家回合顯示
    private void UpdateLightPoint()
    {
        RectTransform point = null;
        RectTransform destination = null;
        int shownId = -1;
        if (lightPoint != null && input.pointRegistry != null
            && (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn))
        {
            shownId = lightPoint.PointId;
            int moved = BoardInterference.IsPending(BoardInterference.Kind.LightMove) ? -1 : lightPoint.MovedPointId;
            if (moved > 0)
            {
                // 這一筆已經連過中心：光點搬過去；還沒有就在那裡畫虛線框
                if (input.LastGesture != null && input.LastGesture.hasTransform)
                    shownId = moved;
                else
                    destination = input.pointRegistry.GetPointTransformById(moved);
            }

            point = input.pointRegistry.GetPointTransformById(shownId);
        }

        UpdateDestination(destination);

        bool breaking = point != null && (StyleActions.Open & SkillArchetype.Break) != 0;
        bool choosing = breaking && input.CanUseCharge;
        int state = point != null
            ? shownId * 1000 + lightPoint.Ordinal * 100 + (breaking ? 10 : 0) + (choosing ? 5 : 0) + input.LightShift + 1
            : 0;
        if (state == drawnLight)
            return;

        drawnLight = state;
        if (lightRing == null)
            CreateLightPoint();

        lightRing.gameObject.SetActive(point != null);
        // 移到對面的光點不用管順序，不顯示數字
        bool movedAway = point != null && shownId != lightPoint.PointId;
        lightBadge.gameObject.SetActive(point != null && !movedAway);
        earlier.gameObject.SetActive(choosing);
        later.gameObject.SetActive(choosing);
        lightNote.gameObject.SetActive(breaking && !movedAway && input.LightShift != 0);
        if (point == null)
            return;

        // 比連到時的外框（半徑 + 11）再外面一圈，兩個不會疊住
        float radius = Radius(point);
        Vector2 center = Center(point);
        lightRing.Set(UiShape.Circle(radius + 23f, center),
            new UiShape.Band(Brown, 3f), new UiShape.Band(Gold, 8f),
            new UiShape.Band(Brown, 2f), new UiShape.Band(Clear));

        int ordinal = lightPoint.Ordinal;
        string label = "第 " + ordinal;
        if (breaking && input.LightShift != 0)
            label = input.LightShift < 0 ? "第 " + (ordinal - 1) + "・" + ordinal : "第 " + ordinal + "・" + (ordinal + 1);

        // 右上角是順序編號和炸彈，小牌放左上；破韌要在兩旁放按鈕，改放正上方
        Vector2 badgeAt = breaking ? center + Vector2.up * (radius + 34f) : center + new Vector2(-1f, 1f) * radius * 0.82f;
        lightBadge.rectTransform.anchoredPosition = badgeAt;
        lightBadge.rectTransform.sizeDelta = new Vector2(label.Length > 4 ? 108f : 84f, PlateHeight);
        lightBadge.Set(UiShape.Hexagon(label.Length > 4 ? 108f : 84f, PlateHeight, 14f, 4f),
            new UiShape.Band(Brown, 3f), new UiShape.Band(Gold));
        lightText.text = label;
        lightNote.text = "原本只有第 " + ordinal;
        lightNote.rectTransform.anchoredPosition = badgeAt + Vector2.up * 38f;
        earlier.rectTransform.anchoredPosition = badgeAt + Vector2.left * 88f;
        later.rectTransform.anchoredPosition = badgeAt + Vector2.right * 88f;
        PaintChoice(earlier, input.LightShift < 0);
        PaintChoice(later, input.LightShift > 0);
    }

    private void UpdateDestination(RectTransform point)
    {
        if (point == null)
        {
            if (destinationFrame != null)
                destinationFrame.gameObject.SetActive(false);
            return;
        }

        if (destinationFrame == null)
        {
            destinationFrame = CreateLayer("LightDestination");
            destinationFrame.SetSiblingIndex(lineLayer.GetSiblingIndex() + 1);
        }

        destinationFrame.gameObject.SetActive(true);
        Vector2 center = Center(point);
        // 圓心沒變就不用重畫
        if (destinationFrame.childCount > 0 && (Vector2)destinationFrame.localPosition == center)
            return;

        destinationFrame.localPosition = center;
        for (int i = destinationFrame.childCount - 1; i >= 0; i--)
            Destroy(destinationFrame.GetChild(i).gameObject);

        float radius = Radius(point) + 23f;
        const int Count = 14;
        for (int i = 0; i < Count; i++)
        {
            float a = i * Mathf.PI * 2f / Count;
            float b = a + Mathf.PI * 2f / Count * 0.6f;
            UiShape.Create("Dash", destinationFrame).Set(UiShape.Taper(
                new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, 9f, 9f),
                new UiShape.Band(Brown, 2.5f), new UiShape.Band(Gold));
        }
    }

    private void CreateLightPoint()
    {
        lightRing = UiShape.Create("LightRing", lineLayer);
        lightRing.transform.SetAsFirstSibling();

        lightBadge = UiShape.Create("LightBadge", topLayer);
        lightText = CreateText(lightBadge.rectTransform, 26);
        lightText.color = Brown;

        lightNote = CreateText(topLayer, 24);
        Outline outline = lightNote.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(0x1A, 0x0C, 0x06, 0xF0);
        outline.effectDistance = new Vector2(2f, -2f);

        earlier = CreateChoice("LightEarlier", "－", -1);
        later = CreateChoice("LightLater", "＋", 1);
    }

    private UiShape CreateChoice(string choiceName, string sign, int shift)
    {
        UiShape shape = UiShape.Create(choiceName, topLayer);
        shape.rectTransform.sizeDelta = new Vector2(58f, 44f);
        shape.raycastTarget = true;
        shape.Set(UiShape.Hexagon(58f, 44f, 14f, 4f),
            new UiShape.Band(PlateFrame, 2f), new UiShape.Band(Copper, 3f), new UiShape.Band(Brown));
        shape.gameObject.AddComponent<UiSoftShadow>();
        CreateText(shape.rectTransform, 30).text = sign;
        shape.gameObject.AddComponent<ChoiceKey>().clicked = () => input.ChooseLightShift(shift);
        TooltipTrigger.Attach(shape.gameObject, () => new TooltipContent("破韌動作")
            .Line(shift < 0 ? "光點數字的前一個順序也算。" : "光點數字的後一個順序也算。"));
        return shape;
    }

    private static void PaintChoice(UiShape shape, bool chosen)
    {
        shape.Paint(new UiShape.Band(PlateFrame, 2f), new UiShape.Band(chosen ? Gold : Copper, chosen ? 5f : 3f),
            new UiShape.Band(Brown));
    }

    // 按下的事件要留在按鈕上，不能往上傳給法陣
    private class ChoiceKey : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        public System.Action clicked;
        public void OnPointerDown(PointerEventData eventData) { }
        public void OnPointerClick(PointerEventData eventData) => clicked?.Invoke();
    }

    /// <summary>光點的「第 N」小牌（教學高亮用）；還沒畫出來是 null</summary>
    public RectTransform LightTag => lightBadge != null && lightBadge.gameObject.activeSelf ? lightBadge.rectTransform : null;

    /// <summary>這個點下面正在顯示的技能名稱牌；沒有是 null（教學高亮用）</summary>
    public RectTransform PlateRect(int pointId)
    {
        foreach (Plate plate in plates)
        {
            if (plate != null && plate.pointId == pointId && plate.root.gameObject.activeSelf)
                return plate.root;
        }

        return null;
    }

    // 技能格下緣的名稱牌，跟著目前抽到的技能換
    private void UpdatePlates()
    {
        if (router == null || input.pointRegistry == null)
            return;

        var shown = router.ShownSkills;
        trailPoints.Clear();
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
            if (skill != null && skill.ReadsLastSegment)
                trailPoints.Add(pointId);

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
            plate.root.sizeDelta = new Vector2(width, PlateHeight);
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
        return StrokeEffectsView.Radius(point);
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
