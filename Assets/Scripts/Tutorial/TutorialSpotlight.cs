using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 教學高亮（共用元件）：壓暗畫面，只讓目標維持原亮度，旁邊放一個小字框。要按的目標加四角框，只要看的不加。
/// 只有亮的地方點得到；畫線步驟只全亮下一個要連的點（加四角框），路線上其他點半亮，另標順序和示範拖曳的小點。
/// 每一步只要給：目標、文字、要不要「點一下繼續」。
/// </summary>
public class TutorialSpotlight : MonoBehaviour
{
    /// <summary>一個亮的地方</summary>
    public struct Target
    {
        public RectTransform rect;
        public bool circle;
        public float padding;
        /// <summary>場景裡的 3D 物件：亮它的模型在畫面上佔的範圍</summary>
        public Transform world;
        /// <summary>只要看的東西：要操作的步驟裡也不加四角框</summary>
        public bool lookOnly;
        /// <summary>畫線步驟：路線上第幾步（1 起算），0 = 不在路線上</summary>
        public int step;

        public Target Look()
        {
            Target copy = this;
            copy.lookOnly = true;
            return copy;
        }

        public Target Step(int order)
        {
            Target copy = this;
            copy.step = order;
            return copy;
        }

        public static Target World(Transform root, float padding = 16f) =>
            new Target { world = root, padding = padding };

        // 只照點擊範圍框（敵人身上分開的武器模型會讓外框大很多）
        public bool hitBoxOnly;

        public static Target Body(Transform root, float padding = 8f) =>
            new Target { world = root, padding = padding, hitBoxOnly = true };

        public static Target Circle(RectTransform rect, float padding = 12f) =>
            new Target { rect = rect, circle = true, padding = padding };

        public static Target Box(RectTransform rect, float padding = 10f) =>
            new Target { rect = rect, padding = padding };
    }

    /// <summary>小字框優先放哪一邊（放不下或會蓋到目標就換邊）</summary>
    public enum Side { Right, Left, Above, Below }

    private const int MaxHoles = 24;
    private const float DimAlpha = 0.86f;
    private const float HalfLit = 0.6f;
    private const float CornerLength = 30f;
    private const float CornerGap = 6f;
    private const float PadX = 28f;
    private const float PadY = 18f;
    private const float Gap = 30f;
    private const float Margin = 20f;
    private const float ClickGuardSeconds = 0.35f;
    private const float DemoSpeed = 430f;
    private const float BoxCorner = 22f;

    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 Outline = new Color32(0x12, 0x09, 0x08, 0xFF);
    private static readonly Color32 Cream = new Color32(0xF5, 0xEA, 0xD2, 0xFF);

    /// <summary>文字裡的關鍵字用金色</summary>
    public static string Key(string text) => "<color=#FFC21A>" + text + "</color>";

    private readonly List<Target> targets = new List<Target>();
    private readonly Vector4[] holes = new Vector4[MaxHoles];
    private readonly float[] radii = new float[MaxHoles];
    private readonly float[] left = new float[MaxHoles];
    private int holeCount;
    // 要加四角框的範圍
    private readonly List<Rect> frames = new List<Rect>();
    private readonly List<UiShape> corners = new List<UiShape>();
    private RectTransform frameLayer;
    private bool pressing;

    private RectTransform canvasRect;
    private Dimmer mask;
    private Material material;
    private RectTransform routeLayer;
    private RectTransform box;
    private Text boxText;
    private Text continueText;
    // 「不再提示」之類的勾選列，放在小字框下緣；沒用到時是 null
    private RectTransform checkRow;
    private const float CheckRowHeight = 52f;
    private Side side;
    // 小字靠著第一個目標擺，不是整群目標的旁邊
    private bool boxNearFirst;

    private bool clickAnywhere;
    private Action clicked;
    private float shownAt;
    private float flashUntil;

    private readonly List<RectTransform> route = new List<RectTransform>();
    private Func<int> connected;
    private readonly List<UiShape> dashes = new List<UiShape>();
    private readonly List<RectTransform> numbers = new List<RectTransform>();
    private UiShape demoDot;
    private float demoTime;

    /// <summary>遮罩本體：洞裡的點擊放行，洞外的吃掉</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    private class Dimmer : MaskableGraphic, IPointerDownHandler, IPointerClickHandler, ICanvasRaycastFilter
    {
        public TutorialSpotlight owner;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            vh.AddVert(new Vector3(r.xMin, r.yMin), color, new Vector2(r.xMin, r.yMin));
            vh.AddVert(new Vector3(r.xMin, r.yMax), color, new Vector2(r.xMin, r.yMax));
            vh.AddVert(new Vector3(r.xMax, r.yMax), color, new Vector2(r.xMax, r.yMax));
            vh.AddVert(new Vector3(r.xMax, r.yMin), color, new Vector2(r.xMax, r.yMin));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
            owner.Blocks(screenPoint);

        public void OnPointerDown(PointerEventData eventData) => owner.HandleDown();
        public void OnPointerClick(PointerEventData eventData) => owner.HandleClick();
    }

    public static TutorialSpotlight Create()
    {
        GameObject go = new GameObject("TutorialSpotlight", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0f;

        TutorialSpotlight spotlight = go.AddComponent<TutorialSpotlight>();
        spotlight.Build();
        return spotlight;
    }

    private void Build()
    {
        canvasRect = (RectTransform)transform;

        RectTransform maskRect = NewRect("Mask", canvasRect);
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.offsetMin = maskRect.offsetMax = Vector2.zero;
        mask = maskRect.gameObject.AddComponent<Dimmer>();
        mask.owner = this;
        material = new Material(Resources.Load<Shader>("Ui/TutorialMask"));
        mask.material = material;

        routeLayer = NewRect("Route", canvasRect);

        frameLayer = NewRect("Frames", canvasRect);

        box = NewRect("Hint", canvasRect);
        box.gameObject.AddComponent<UiPanelFrame>().raycastTarget = false;
        boxText = NewText("Text", box, 28, Cream);
        boxText.lineSpacing = 1.1f;

        continueText = NewText("Continue", canvasRect, 26, Cream);
        continueText.text = "點一下繼續";
        continueText.rectTransform.anchorMin = continueText.rectTransform.anchorMax =
            continueText.rectTransform.pivot = new Vector2(1f, 0f);
        continueText.rectTransform.anchoredPosition = new Vector2(-40f, 30f);
        continueText.rectTransform.sizeDelta = new Vector2(220f, 40f);
        continueText.alignment = TextAnchor.LowerRight;

        Hide();
    }

    private void OnDestroy()
    {
        if (material != null)
            Destroy(material);
    }

    /// <summary>亮出目標和小字。</summary>
    /// <param name="onClick">給了就是「點一下繼續」的步驟：點任何地方都算，目標本身不能操作</param>
    public void Show(IEnumerable<Target> lit, string text, Side preferred = Side.Right, Action onClick = null,
        bool nearFirst = false)
    {
        ClearRoute();
        targets.Clear();
        targets.AddRange(lit);
        side = preferred;
        boxNearFirst = nearFirst;
        clicked = onClick;
        clickAnywhere = onClick != null;
        pressing = onClick == null;
        shownAt = Time.unscaledTime;
        flashUntil = 0f;

        gameObject.SetActive(true);
        material.SetFloat("_Dim", DimAlpha);
        continueText.gameObject.SetActive(clickAnywhere);
        box.gameObject.SetActive(true);
        ClearCheckbox();
        SetText(text);
        Refresh();
    }

    /// <summary>
    /// 在小字框下緣加一列勾選。按它只切換勾選，不算「點一下繼續」。要在 <see cref="Show"/> 之後呼叫。
    /// </summary>
    public void ShowCheckbox(string label, Action<bool> changed)
    {
        ClearCheckbox();
        checkRow = NewRect("Check", box);

        // 整列都點得到（透明底），差一點點沒按到方框也不會變成繼續
        Image hit = checkRow.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        Text text = NewText("Label", checkRow, 24, Cream);
        text.text = label;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        float labelWidth = text.preferredWidth;
        const float square = 26f;
        const float spacing = 12f;
        float start = -(square + spacing + labelWidth) * 0.5f;
        text.rectTransform.sizeDelta = new Vector2(labelWidth, CheckRowHeight);
        text.rectTransform.anchoredPosition = new Vector2(start + square + spacing + labelWidth * 0.5f, 0f);

        RectTransform frame = NewSquare("Frame", checkRow, square, Gold);
        frame.anchoredPosition = new Vector2(start + square * 0.5f, 0f);
        NewSquare("Hole", frame, square - 6f, Outline);
        GameObject tick = NewSquare("Tick", frame, square - 12f, Gold).gameObject;
        tick.SetActive(false);

        checkRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
        {
            tick.SetActive(!tick.activeSelf);
            changed(tick.activeSelf);
        });

        Vector2 size = box.sizeDelta;
        size = new Vector2(Mathf.Max(size.x, square + spacing + labelWidth + PadX * 2f), size.y + CheckRowHeight);
        box.sizeDelta = size;
        boxText.rectTransform.anchoredPosition = new Vector2(0f, CheckRowHeight * 0.5f);
        checkRow.sizeDelta = new Vector2(size.x, CheckRowHeight);
        checkRow.anchoredPosition = new Vector2(0f, -size.y * 0.5f + CheckRowHeight * 0.5f + 6f);
        Refresh();
    }

    private void ClearCheckbox()
    {
        boxText.rectTransform.anchoredPosition = Vector2.zero;
        if (checkRow == null)
            return;

        checkRow.gameObject.SetActive(false);
        Destroy(checkRow.gameObject);
        checkRow = null;
    }

    private static RectTransform NewSquare(string name, Transform parent, float size, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }

    /// <summary>
    /// 畫線步驟：標順序、小點示範拖曳。要在 <see cref="Show"/> 之後呼叫，
    /// 路線上的目標要用 <see cref="Target.Step"/> 標第幾步。
    /// </summary>
    /// <param name="connectedCount">玩家目前照路線連了幾個點</param>
    public void ShowRoute(IReadOnlyList<RectTransform> points, Func<int> connectedCount)
    {
        ClearRoute();
        route.AddRange(points);
        connected = connectedCount;
        demoTime = 0f;

        for (int i = 0; i < route.Count - 1; i++)
        {
            UiShape segment = UiShape.Create("Dashes" + i, routeLayer);
            dashes.Add(segment);
        }

        demoDot = UiShape.Create("Demo", routeLayer);
        demoDot.Set(UiShape.Circle(13f), new UiShape.Band(Outline, 3f), new UiShape.Band(Gold));

        for (int i = 0; i < route.Count; i++)
        {
            RectTransform badge = NewRect("Number" + (i + 1), routeLayer);
            UiShape disc = UiShape.Create("Disc", badge);
            disc.Set(UiShape.Circle(21f), new UiShape.Band(Outline, 3f), new UiShape.Band(Gold));
            Text label = NewText("Text", badge, 26, Outline);
            label.font = UiFonts.Bold;
            label.text = (i + 1).ToString();
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.sizeDelta = new Vector2(50f, 50f);
            numbers.Add(badge);
        }

        Refresh();
    }

    /// <summary>出招、敵人回合時用：看不出來，但什麼都點不到</summary>
    public void Block()
    {
        ClearRoute();
        targets.Clear();
        clicked = null;
        clickAnywhere = false;
        gameObject.SetActive(true);
        material.SetFloat("_Dim", 0f);
        box.gameObject.SetActive(false);
        continueText.gameObject.SetActive(false);
        Refresh();
    }

    public void Hide()
    {
        ClearRoute();
        targets.Clear();
        clicked = null;
        clickAnywhere = false;
        gameObject.SetActive(false);
    }

    /// <summary>四角框閃一下（點錯地方、連錯時提醒）</summary>
    public void Flash() => flashUntil = Time.unscaledTime + 0.45f;

    /// <summary>這個螢幕座標的點擊會不會被擋下來</summary>
    public bool Blocks(Vector2 screenPoint)
    {
        if (clickAnywhere || targets.Count == 0)
            return true;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 local);
        for (int i = 0; i < holeCount; i++)
        {
            Vector2 d = local - new Vector2(holes[i].x, holes[i].y);
            float r = radii[i];
            Vector2 q = new Vector2(Mathf.Abs(d.x) - holes[i].z + r, Mathf.Abs(d.y) - holes[i].w + r);
            float distance = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            if (distance <= 0f)
                return false;
        }

        return true;
    }

    private void HandleDown()
    {
        if (!clickAnywhere && targets.Count > 0)
            Flash();
    }

    private void HandleClick()
    {
        if (!clickAnywhere || Time.unscaledTime - shownAt < ClickGuardSeconds)
            return;

        Action next = clicked;
        clicked = null;
        clickAnywhere = false;
        next?.Invoke();
    }

    private void LateUpdate() => Refresh();

    // 目標會動（進場動畫、敵人走位），每一格重算
    private void Refresh()
    {
        holeCount = 0;
        frames.Clear();
        int next = route.Count > 0 ? (connected != null ? connected() : 0) + 1 : 0;
        Rect nextArea = default;
        bool hasNextArea = false;
        for (int i = 0; i < targets.Count && holeCount < MaxHoles; i++)
        {
            Target target = targets[i];
            Rect area;
            if (target.world != null)
            {
                if (!TryWorldRect(target.world, target.hitBoxOnly, out area))
                    continue;
            }
            else
            {
                if (target.rect == null || !target.rect.gameObject.scene.IsValid())
                    continue;

                area = LocalRect(target.rect);
            }

            Vector2 half = area.size * 0.5f + Vector2.one * target.padding;
            if (target.circle)
                half = Vector2.one * Mathf.Max(half.x, half.y);

            holes[holeCount] = new Vector4(area.center.x, area.center.y, half.x, half.y);
            radii[holeCount] = target.circle ? half.x : Mathf.Min(BoxCorner, Mathf.Min(half.x, half.y));

            bool isNext = target.step > 0 && target.step == next;
            left[holeCount] = target.step > 0 && !isNext ? HalfLit : 0f;
            Rect hole = new Rect(area.center - half, half * 2f);
            if (isNext)
            {
                // 點和下面的名稱牌框在一起
                nextArea = hasNextArea
                    ? Rect.MinMaxRect(Mathf.Min(nextArea.xMin, hole.xMin), Mathf.Min(nextArea.yMin, hole.yMin),
                        Mathf.Max(nextArea.xMax, hole.xMax), Mathf.Max(nextArea.yMax, hole.yMax))
                    : hole;
                hasNextArea = true;
            }
            else if (pressing && route.Count == 0 && !target.lookOnly)
            {
                frames.Add(hole);
            }

            holeCount++;
        }

        if (hasNextArea)
            frames.Add(nextArea);
        FitFrames();
        DrawCorners();

        material.SetVectorArray("_Holes", holes);
        material.SetFloatArray("_Radii", radii);
        material.SetFloatArray("_Left", left);
        material.SetInt("_HoleCount", holeCount);

        if (box.gameObject.activeSelf)
            PlaceBox();
        if (route.Count > 0)
            UpdateRoute();
    }

    // 每個範圍四個角，每個角是一橫一直；深色墊在金色下面
    // 框不超出畫面；左右相鄰而疊到的兩個框，從中間分開
    private void FitFrames()
    {
        Rect screen = canvasRect.rect;
        const float inset = CornerGap + 12f;
        for (int i = 0; i < frames.Count; i++)
        {
            Rect f = frames[i];
            frames[i] = Rect.MinMaxRect(Mathf.Max(f.xMin, screen.xMin + inset), Mathf.Max(f.yMin, screen.yMin + inset),
                Mathf.Min(f.xMax, screen.xMax - inset), Mathf.Min(f.yMax, screen.yMax - inset));
        }

        for (int i = 0; i < frames.Count; i++)
        {
            for (int j = 0; j < frames.Count; j++)
            {
                Rect a = frames[i];
                Rect b = frames[j];
                float overlapX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float overlapY = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (a.center.x >= b.center.x || overlapX <= -2f * CornerGap || overlapY <= overlapX)
                    continue;

                float middle = (a.xMax + b.xMin) * 0.5f;
                a.xMax = middle - CornerGap - 4f;
                b.xMin = middle + CornerGap + 4f;
                frames[i] = a;
                frames[j] = b;
            }
        }
    }

    private void DrawCorners()
    {
        float push = Time.unscaledTime < flashUntil
            ? 10f * Mathf.Abs(Mathf.Sin((flashUntil - Time.unscaledTime) * 14f))
            : 0f;

        int used = 0;
        foreach (Rect frame in frames)
        {
            Vector2 center = frame.center;
            Vector2 half = frame.size * 0.5f + Vector2.one * (CornerGap + push);
            float length = Mathf.Min(CornerLength, Mathf.Min(half.x, half.y) * 0.7f);
            for (int pass = 0; pass < 2; pass++)
            {
                float width = pass == 0 ? 14f : 7f;
                float cap = width * 0.5f;
                Color32 tint = pass == 0 ? Outline : Gold;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 way = new Vector2(k % 2 == 0 ? -1f : 1f, k < 2 ? -1f : 1f);
                    Vector2 at = center + Vector2.Scale(way, half);
                    Vector2 inX = new Vector2(-way.x, 0f);
                    Vector2 inY = new Vector2(0f, -way.y);
                    float extra = pass == 0 ? 3.5f : 0f;
                    Corner(used++).Set(UiShape.Taper(at - inX * cap, at + inX * (length + extra), width, width), new UiShape.Band(tint));
                    Corner(used++).Set(UiShape.Taper(at - inY * cap, at + inY * (length + extra), width, width), new UiShape.Band(tint));
                }
            }
        }

        for (int i = 0; i < corners.Count; i++)
            corners[i].gameObject.SetActive(i < used);
    }

    private UiShape Corner(int index)
    {
        while (corners.Count <= index)
            corners.Add(UiShape.Create("Corner", frameLayer));

        return corners[index];
    }

    private Rect LocalRect(RectTransform target)
    {
        Canvas canvas = target.GetComponentInParent<Canvas>(true).rootCanvas;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;

        Vector3[] corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // 只算模型，火焰之類的粒子範圍太大
    private bool TryWorldRect(Transform root, bool hitBoxOnly, out Rect area)
    {
        area = default;
        Camera cam = Camera.main;
        if (cam == null || !root.gameObject.activeInHierarchy)
            return false;

        List<Bounds> parts = hitBoxOnly ? new List<Bounds>() : root.GetComponentsInChildren<Renderer>()
            .Where(item => item.enabled && (item is MeshRenderer || item is SkinnedMeshRenderer)
                && !item.name.EndsWith("_FootShadow"))
            .Select(item => item.bounds)
            .ToList();
        // 營火、帳棚的點擊範圍是空物件上的碰撞框，模型放在別的地方
        if (parts.Count == 0)
            parts = root.GetComponentsInChildren<Collider>().Where(item => item.enabled).Select(item => item.bounds).ToList();

        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        foreach (Bounds bounds in parts)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector2 screen = cam.WorldToScreenPoint(corner);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
        }

        if (min.x > max.x)
            return false;

        area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private void SetText(string text)
    {
        boxText.text = text;
        boxText.alignment = TextAnchor.MiddleCenter;
        boxText.horizontalOverflow = HorizontalWrapMode.Overflow;
        boxText.verticalOverflow = VerticalWrapMode.Overflow;
        Vector2 size = new Vector2(boxText.preferredWidth + PadX * 2f, boxText.preferredHeight + PadY * 2f);
        box.sizeDelta = size;
        boxText.rectTransform.sizeDelta = size;
    }

    // 照偏好的順序找一個放得下、又不蓋到任何目標的位置
    private void PlaceBox()
    {
        Vector2 half = box.sizeDelta * 0.5f;
        Rect screen = canvasRect.rect;
        if (holeCount == 0)
        {
            box.anchoredPosition = new Vector2(0f, screen.height * 0.25f);
            return;
        }

        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        for (int i = 0; i < holeCount; i++)
        {
            Vector2 center = new Vector2(holes[i].x, holes[i].y);
            Vector2 extent = new Vector2(holes[i].z, holes[i].w);
            min = Vector2.Min(min, center - extent);
            max = Vector2.Max(max, center + extent);
        }

        Vector2 middle = (min + max) * 0.5f;
        Vector2 best = Vector2.zero;
        // 整群旁邊放不下時，改靠在第一個目標旁邊，只要不蓋到任何一個亮的地方
        Vector2 firstMin = new Vector2(holes[0].x - holes[0].z, holes[0].y - holes[0].w);
        Vector2 firstMax = new Vector2(holes[0].x + holes[0].z, holes[0].y + holes[0].w);
        if (boxNearFirst)
        {
            min = firstMin;
            max = firstMax;
            middle = (min + max) * 0.5f;
        }

        for (int attempt = -1; attempt < 9; attempt++)
        {
            Side candidate = attempt < 0 ? side : (Side)(attempt % 4);
            if (attempt == 4)
            {
                min = firstMin;
                max = firstMax;
                middle = (min + max) * 0.5f;
            }

            if (attempt == 8)
                candidate = side;
            Vector2 position = candidate switch
            {
                Side.Right => new Vector2(max.x + Gap + half.x, middle.y),
                Side.Left => new Vector2(min.x - Gap - half.x, middle.y),
                Side.Above => new Vector2(middle.x, max.y + Gap + half.y),
                _ => new Vector2(middle.x, min.y - Gap - half.y)
            };

            // 沿著那一邊滑進畫面裡
            if (candidate == Side.Right || candidate == Side.Left)
                position.y = Mathf.Clamp(position.y, screen.yMin + Margin + half.y, screen.yMax - Margin - half.y);
            else
                position.x = Mathf.Clamp(position.x, screen.xMin + Margin + half.x, screen.xMax - Margin - half.x);

            Vector2 clamped = new Vector2(
                Mathf.Clamp(position.x, screen.xMin + Margin + half.x, screen.xMax - Margin - half.x),
                Mathf.Clamp(position.y, screen.yMin + Margin + half.y, screen.yMax - Margin - half.y));
            if (attempt < 0)
                best = clamped;
            if (clamped == position && !CoversHole(position, half))
            {
                best = position;
                break;
            }
        }

        box.anchoredPosition = best;
    }

    private bool CoversHole(Vector2 center, Vector2 half)
    {
        for (int i = 0; i < holeCount; i++)
        {
            if (Mathf.Abs(center.x - holes[i].x) < half.x + holes[i].z
                && Mathf.Abs(center.y - holes[i].y) < half.y + holes[i].w)
                return true;
        }

        return false;
    }

    private void UpdateRoute()
    {
        List<Vector2> centers = new List<Vector2>(route.Count);
        List<float> sizes = new List<float>(route.Count);
        foreach (RectTransform point in route)
        {
            Rect area = LocalRect(point);
            centers.Add(area.center);
            sizes.Add(area.width * 0.5f);
        }

        int done = connected != null ? connected() : 0;
        for (int i = 0; i < dashes.Count; i++)
        {
            // 已經畫過的段落讓位給玩家的線
            dashes[i].gameObject.SetActive(i >= done - 1);
            DrawDashes(dashes[i], centers[i], centers[i + 1], sizes[i] + 14f, sizes[i + 1] + 14f);
        }

        for (int i = 0; i < numbers.Count; i++)
            numbers[i].anchoredPosition = centers[i] + new Vector2(sizes[i], sizes[i]) * 0.72f;

        // 示範的小點：還沒開始畫的時候沿著路線走
        demoDot.gameObject.SetActive(done == 0);
        if (done != 0)
        {
            demoTime = 0f;
            return;
        }

        float total = 0f;
        for (int i = 1; i < centers.Count; i++)
            total += Vector2.Distance(centers[i - 1], centers[i]);

        demoTime += Time.unscaledDeltaTime;
        float travel = Mathf.Repeat(demoTime * DemoSpeed, total + DemoSpeed * 0.5f);
        Vector2 at = centers[centers.Count - 1];
        for (int i = 1; i < centers.Count; i++)
        {
            float length = Vector2.Distance(centers[i - 1], centers[i]);
            if (travel <= length)
            {
                at = Vector2.Lerp(centers[i - 1], centers[i], travel / length);
                break;
            }

            travel -= length;
        }

        demoDot.rectTransform.anchoredPosition = at;
    }

    // 一段虛線：每一小段是一個子物件，長度固定所以只在第一次建立
    private void DrawDashes(UiShape parent, Vector2 from, Vector2 to, float trimFrom, float trimTo)
    {
        const float dash = 22f;
        const float space = 16f;
        float length = Vector2.Distance(from, to) - trimFrom - trimTo;
        int count = Mathf.Max(0, Mathf.FloorToInt((length + space) / (dash + space)));
        Vector2 dir = (to - from).normalized;
        Vector2 start = from + dir * (trimFrom + (length - (count * (dash + space) - space)) * 0.5f);

        while (parent.transform.childCount < count)
            UiShape.Create("Dash", parent.transform);

        for (int i = 0; i < parent.transform.childCount; i++)
        {
            UiShape shape = parent.transform.GetChild(i).GetComponent<UiShape>();
            shape.gameObject.SetActive(i < count);
            if (i >= count)
                continue;

            Vector2 a = start + dir * (i * (dash + space));
            shape.Set(UiShape.Taper(a, a + dir * dash, 8f, 8f), new UiShape.Band(Gold));
        }
    }

    private void ClearRoute()
    {
        route.Clear();
        dashes.Clear();
        numbers.Clear();
        demoDot = null;
        connected = null;

        if (routeLayer == null)
            return;

        for (int i = routeLayer.childCount - 1; i >= 0; i--)
        {
            routeLayer.GetChild(i).gameObject.SetActive(false);
            Destroy(routeLayer.GetChild(i).gameObject);
        }
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static Text NewText(string name, Transform parent, int size, Color color)
    {
        Text text = NewRect(name, parent).gameObject.AddComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        text.supportRichText = true;
        return text;
    }
}
