using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 在 3D 場景某個位置跳出一行會往上飄、淡出的文字（傷害、護盾、狀態…之類的提示）。
/// 用 World Space Canvas 實作，大小以「世界單位的字高」指定，不受場景縮放影響。
/// 用過的文字會收進物件池重複使用，多段攻擊、多個敵人時不會一直生成和銷毀。
/// </summary>
public static class WorldPopupText
{
    private const float FontSize = 72f;
    private const float RiseTime = 1.0f;

    private static readonly Color OutlineColor = new Color(0f, 0f, 0f, 0.95f);
    private static readonly Stack<Popup> Pool = new Stack<Popup>();

    private class Popup
    {
        public GameObject root;
        public RectTransform rect;
        public Text label;
        public Outline outline;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool()
    {
        Pool.Clear();
    }

    public static void Spawn(Vector3 worldPosition, float worldHeight, string text, Color color)
    {
        if (string.IsNullOrEmpty(text) || worldHeight <= 0f)
            return;

        Popup popup = Take();
        RectTransform rect = popup.rect;
        float scale = worldHeight / FontSize;

        rect.position = worldPosition;
        Camera cam = Camera.main;
        if (cam != null)
            rect.rotation = cam.transform.rotation;

        popup.label.text = text;
        popup.label.color = color;
        popup.outline.effectColor = OutlineColor;

        // 彈出 → 往上飄 → 淡出，結束後收回池子
        rect.localScale = Vector3.zero;
        popup.root.SetActive(true);

        Sequence sequence = DOTween.Sequence().SetLink(popup.root);
        sequence.Append(rect.DOScale(Vector3.one * scale * 1.25f, 0.14f).SetEase(Ease.OutBack));
        sequence.Append(rect.DOScale(Vector3.one * scale, 0.08f));
        sequence.Join(rect.DOMove(worldPosition + Vector3.up * worldHeight * 1.8f, RiseTime).SetEase(Ease.OutQuad));
        sequence.Insert(RiseTime * 0.6f, popup.label.DOFade(0f, RiseTime * 0.4f));
        sequence.Insert(RiseTime * 0.6f, popup.outline.DOFade(0f, RiseTime * 0.4f));
        sequence.OnComplete(() =>
        {
            popup.root.SetActive(false);
            Pool.Push(popup);
        });
    }

    private static Popup Take()
    {
        while (Pool.Count > 0)
        {
            Popup popup = Pool.Pop();
            if (popup.root != null)   // 換場景時可能已經被銷毀
                return popup;
        }

        return Create();
    }

    private static Popup Create()
    {
        GameObject root = new GameObject("PopupText", typeof(RectTransform), typeof(Canvas));
        root.SetActive(false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500;

        RectTransform rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(900f, 140f);

        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        Text label = textObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = Mathf.RoundToInt(FontSize);
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;

        Outline outline = textObject.GetComponent<Outline>();
        outline.effectDistance = new Vector2(3f, -3f);

        return new Popup { root = root, rect = rect, label = label, outline = outline };
    }
}
