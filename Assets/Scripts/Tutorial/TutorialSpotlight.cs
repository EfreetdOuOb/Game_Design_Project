using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 教學高亮（共用元件）：壓暗畫面，只讓目標維持原亮度、外圈一圈亮金框，旁邊放一個小字框。
/// 只有亮的地方點得到；畫線步驟另外標路線順序、下一個點的縮放框和示範拖曳的小點。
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

        public static Target World(Transform root, float padding = 16f) =>
            new Target { world = root, padding = padding };

        public static Target Circle(RectTransform rect, float padding = 12f) =>
            new Target { rect = rect, circle = true, padding = padding };

        public static Target Box(RectTransform rect, float padding = 10f) =>
            new Target { rect = rect, padding = padding };
    }

    /// <summary>小字框優先放哪一邊（放不下或會蓋到目標就換邊）</summary>
    public enum Side { Right, Left, Above, Below }

    private const int MaxHoles = 16;
    private const float DimAlpha = 0.86f;
    private const float RimWidth = 4f;
    private const float Gap = 30f;
    private const float Margin = 20f;
    private const float ClickGuardSeconds = 0.35f;
    private const float DemoSpeed = 430f;
    private const float BoxCorner = 22f;

    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 Brown = new Color32(0x2E, 0x1C, 0x14, 0xFA);
    private static readonly Color32 Outline = new Color32(0x12, 0x09, 0x08, 0xFF);
    private static readonly Color32 Cream = new Color32(0xF5, 0xEA, 0xD2, 0xFF);
    private static readonly Color32 Shadow = new Color32(0x08, 0x04, 0x0C, 0x99);

    /// <summary>文字裡的關鍵字用金色</summary>
    public static string Key(string text) => "<color=#FFC21A>" + text + "</color>";

    private readonly List<Target> targets = new List<Target>();
    private readonly Vector4[] holes = new Vector4[MaxHoles];
    private readonly float[] radii = new float[MaxHoles];
    private int holeCount;

    private RectTransform canvasRect;
    private Dimmer mask;
    private Material material;
    private RectTransform routeLayer;
    private RectTransform box;
    private UiShape boxShape;
    private UiShape boxShadow;
    private Text boxText;
    private Text continueText;
    private Side side;

    private bool clickAnywhere;
    private Action clicked;
    private float shownAt;
    private float flashUntil;

    private readonly List<RectTransform> route = new List<RectTransform>();
    private Func<int> connected;
    private readonly List<UiShape> dashes = new List<UiShape>();
    private readonly List<RectTransform> numbers = new List<RectTransform>();
    private UiShape ring;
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

        box = NewRect("Hint", canvasRect);
        boxShadow = UiShape.Create("Shadow", box);
        boxShape = UiShape.Create("Back", box);
        boxText = NewText("Text", box, 28, Cream);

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
    public void Show(IEnumerable<Target> lit, string text, Side preferred = Side.Right, Action onClick = null)
    {
        ClearRoute();
        targets.Clear();
        targets.AddRange(lit);
        side = preferred;
        clicked = onClick;
        clickAnywhere = onClick != null;
        shownAt = Time.unscaledTime;
        flashUntil = 0f;

        gameObject.SetActive(true);
        material.SetFloat("_Dim", DimAlpha);
        continueText.gameObject.SetActive(clickAnywhere);
        box.gameObject.SetActive(true);
        SetText(text);
        Refresh();
    }

    /// <summary>畫線步驟：標順序、下一個點縮放、小點示範拖曳。要在 <see cref="Show"/> 之後呼叫。</summary>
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

        ring = UiShape.Create("Next", routeLayer);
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

    /// <summary>亮框閃一下（點錯地方、連錯時提醒）</summary>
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
        for (int i = 0; i < targets.Count && holeCount < MaxHoles; i++)
        {
            Target target = targets[i];
            Rect area;
            if (target.world != null)
            {
                if (!TryWorldRect(target.world, out area))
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
            holeCount++;
        }

        material.SetVectorArray("_Holes", holes);
        material.SetFloatArray("_Radii", radii);
        material.SetInt("_HoleCount", holeCount);
        bool flashing = Time.unscaledTime < flashUntil;
        material.SetFloat("_RimWidth", flashing ? RimWidth + 10f * Mathf.Abs(Mathf.Sin((flashUntil - Time.unscaledTime) * 14f)) : RimWidth);

        if (box.gameObject.activeSelf)
            PlaceBox();
        if (route.Count > 0)
            UpdateRoute();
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
    private bool TryWorldRect(Transform root, out Rect area)
    {
        area = default;
        Camera cam = Camera.main;
        if (cam == null || !root.gameObject.activeInHierarchy)
            return false;

        List<Bounds> parts = root.GetComponentsInChildren<Renderer>()
            .Where(item => item.enabled && (item is MeshRenderer || item is SkinnedMeshRenderer))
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
        Vector2 size = new Vector2(boxText.preferredWidth + 56f, boxText.preferredHeight + 34f);
        box.sizeDelta = size;
        boxText.rectTransform.sizeDelta = size;

        float w = size.x * 0.5f;
        float h = size.y * 0.5f;
        Vector2[] outline = UiShape.Rounded(new[]
        {
            new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h)
        }, 14f);
        boxShadow.Set(outline, new UiShape.Band(Shadow));
        boxShadow.rectTransform.anchoredPosition = new Vector2(7f, -8f);
        boxShape.Set(outline, new UiShape.Band(Outline, 4f), new UiShape.Band(Brown));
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
        for (int attempt = -1; attempt < 4; attempt++)
        {
            Side candidate = attempt < 0 ? side : (Side)attempt;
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
            if (clamped == position)
            {
                best = position;
                break;
            }
        }

        box.anchoredPosition = best;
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

        bool hasNext = done < route.Count;
        ring.gameObject.SetActive(hasNext);
        if (hasNext)
        {
            float radius = sizes[done] + 22f + 9f * Mathf.Sin(Time.unscaledTime * 6f);
            ring.rectTransform.anchoredPosition = centers[done];
            ring.Set(UiShape.Circle(radius), new UiShape.Band(Gold, 6f), new UiShape.Band(new Color32(0xFF, 0xC2, 0x1A, 0)));
        }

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
        ring = null;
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
