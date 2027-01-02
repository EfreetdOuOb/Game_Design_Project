using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 休息區 3D 物件上方的文字標籤：一行名稱一直顯示（讓玩家分得出哪個是哪個），
/// 游標移上去才在下面多顯示一行效果說明，平常畫面上只有兩行小字，不會雜亂。
/// 由 <see cref="RestNodePanelUI"/> 為每個 <see cref="RestSpotSelectable"/> 建立一個。
/// </summary>
public class RestSpotLabelUI : MonoBehaviour
{
    private static readonly Color TitleColor = UiPalette.Cream;
    private static readonly Color HintColor = UiPalette.Gold;
    private static readonly Color DisabledColor = new Color(0.78f, 0.76f, 0.72f, 0.5f);

    private RestSpotSelectable spot;
    private RectTransform rect;
    private RectTransform parentRect;
    private CanvasGroup group;
    private Text titleText;
    private Text hintText;
    private CanvasGroup hintGroup;
    private Tween hintTween;
    private Camera worldCamera;

    /// <summary>名稱那一行的範圍（教學高亮用）</summary>
    public RectTransform TitleRect => titleText.rectTransform;

    public static RestSpotLabelUI Create(RectTransform parent, RestSpotSelectable spot, Font font)
    {
        GameObject root = new GameObject(spot.name + "_Label", typeof(RectTransform), typeof(CanvasGroup), typeof(RestSpotLabelUI));
        root.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        // 排在面板最底層，冥想（技能升級）畫面等其他子畫面開啟時會蓋住標籤，不會字疊在上面
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(520f, 110f);

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        Text title = CreateText("Title", rect, font, 40, new Vector2(0f, 52f), new Vector2(520f, 56f));
        Text hint = CreateText("Hint", rect, font, 30, new Vector2(0f, 6f), new Vector2(520f, 44f));
        hint.color = HintColor;
        CanvasGroup hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;

        RestSpotLabelUI label = root.GetComponent<RestSpotLabelUI>();
        label.spot = spot;
        label.rect = rect;
        label.parentRect = parent;
        label.group = group;
        label.titleText = title;
        label.hintText = hint;
        label.hintGroup = hintGroup;
        spot.HoverChanged += label.Refresh;
        label.Refresh(spot);
        return label;
    }

    private static Text CreateText(string name, RectTransform parent, Font font, int size, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.LowerCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = TitleColor;
        text.raycastTarget = false;

        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.02f, 0.02f, 0.02f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private void OnDestroy()
    {
        hintTween?.Kill();
        if (spot != null)
            spot.HoverChanged -= Refresh;
    }

    private void LateUpdate()
    {
        if (spot == null)
            return;

        if (worldCamera == null)
            worldCamera = Camera.main;

        if (worldCamera == null)
            return;

        Vector3 screen = worldCamera.WorldToScreenPoint(spot.LabelWorldPosition);
        bool visible = screen.z > 0f;
        group.alpha = visible ? (spot.State == RestSpotState.Available ? 1f : 0.85f) : 0f;
        if (!visible)
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screen, null, out Vector2 local))
            rect.anchoredPosition = local;
    }

    /// <summary>名稱、說明、狀態有變時更新</summary>
    public void Refresh(RestSpotSelectable changed)
    {
        if (spot == null)
            return;

        switch (spot.State)
        {
            case RestSpotState.Done:
                titleText.text = spot.Title + "（已使用）";
                titleText.color = DisabledColor;
                break;
            case RestSpotState.Locked:
                titleText.text = spot.Title + "（不可選）";
                titleText.color = DisabledColor;
                break;
            default:
                titleText.text = spot.Title;
                titleText.color = TitleColor;
                break;
        }

        titleText.rectTransform.sizeDelta = new Vector2(titleText.preferredWidth, titleText.rectTransform.sizeDelta.y);
        hintText.text = spot.Hint;
        bool showHint = spot.State == RestSpotState.Available && (spot.IsHovered || spot.IsSelected) && !string.IsNullOrEmpty(spot.Hint);
        hintTween?.Kill();
        hintTween = hintGroup.DOFade(showHint ? 1f : 0f, 0.12f).SetUpdate(true).SetLink(gameObject);
    }
}
