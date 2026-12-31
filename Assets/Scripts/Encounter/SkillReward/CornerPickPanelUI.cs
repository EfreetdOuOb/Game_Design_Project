using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 選一個角落變成技能槽：畫面壓暗只亮法陣，點角落先預覽、可以改點別的，按「就選這裡」才確定。一定要選。
/// 由 <see cref="GameFlowController.PickSkillCorner"/> 打開。掛在鋪滿畫面的物件上，除了按鈕以外的內容都用程式建。
/// </summary>
public class CornerPickPanelUI : MonoBehaviour
{
    [Tooltip("「就選這裡」")]
    [SerializeField] private Button _confirmButton;
    [Tooltip("法陣所在的面板；休息之類的畫面會把它收掉，選角落時要打開")]
    [SerializeField] private GameObject _magicPanel;
    [Tooltip("選角落時整個收起來的畫面（玩家血量環）")]
    [SerializeField] private GameObject _playerHealthBar;
    [Tooltip("怪物生成的位置；底下的模型和血條只關顯示，不停用物件")]
    [SerializeField] private Transform _enemyAnchor;

    private class Corner
    {
        public int pointId;
        public RectTransform root;
        public UiShape ring;
        public Text label;
    }

    private static readonly Color32 FrameColor = new Color32(0xD8, 0xA7, 0x66, 0xFF);
    private static readonly Color32 PickedColor = new Color32(0xFF, 0xC2, 0x1A, 0xFF);

    private const float CornerRadius = 74f;

    private readonly List<Corner> corners = new List<Corner>();
    private UiSpotlight shade;
    private int picked;
    private bool magicPanelWasActive;
    private bool healthBarWasActive;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private ChargeBarUI chargeBar;
    private Action done;

    private void Awake()
    {
        _confirmButton.onClick.AddListener(Confirm);
        BuildStaticContent();
    }

    /// <summary>教學高亮用：可以選的角落（圓）</summary>
    public IEnumerable<RectTransform> CornerRects()
    {
        foreach (Corner corner in corners)
            yield return corner.root;
    }

    public RectTransform ConfirmRect => (RectTransform)_confirmButton.transform;

    /// <returns>沒有角落可以選（技能槽滿了）時是 false</returns>
    public bool TryOpen(Action onPicked)
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (registry == null || registry.SkillSlotCount >= GesturePointRegistry.MaxSkillSlots || gameObject.activeSelf)
            return false;

        done = onPicked;
        picked = 0;
        magicPanelWasActive = _magicPanel.activeSelf;
        _magicPanel.SetActive(true);
        MagicCircleMotion motion = _magicPanel.GetComponentInChildren<MagicCircleMotion>();
        if (motion != null && motion.IsCollapsed)
            motion.ShowImmediately();

        chargeBar = _magicPanel.GetComponentInChildren<ChargeBarUI>();
        chargeBar?.SetVisible(false);
        HideBattleObjects();

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        BuildCorners(registry);
        RefreshCorners();
        return true;
    }

    /// <summary>不選直接收掉（只有重新開始一局時用）</summary>
    public void Close()
    {
        if (!gameObject.activeSelf)
            return;

        done = null;
        chargeBar?.SetVisible(true);
        ShowBattleObjects();
        _magicPanel.SetActive(magicPanelWasActive);
        gameObject.SetActive(false);
    }

    private void HideBattleObjects()
    {
        healthBarWasActive = _playerHealthBar.activeSelf;
        _playerHealthBar.SetActive(false);

        foreach (Renderer item in _enemyAnchor.GetComponentsInChildren<Renderer>())
        {
            if (!item.enabled)
                continue;
            item.enabled = false;
            hiddenRenderers.Add(item);
        }

        foreach (Canvas item in _enemyAnchor.GetComponentsInChildren<Canvas>())
        {
            if (!item.enabled)
                continue;
            item.enabled = false;
            hiddenCanvases.Add(item);
        }
    }

    private void ShowBattleObjects()
    {
        _playerHealthBar.SetActive(healthBarWasActive);
        foreach (Renderer item in hiddenRenderers)
            if (item != null) item.enabled = true;
        foreach (Canvas item in hiddenCanvases)
            if (item != null) item.enabled = true;
        hiddenRenderers.Clear();
        hiddenCanvases.Clear();
    }

    private void Confirm()
    {
        if (picked == 0 || !GesturePointRegistry.Instance.TryConvertCorner(picked))
            return;

        Action callback = done;
        Close();
        callback?.Invoke();
    }

    // 亮的圓和角落框跟著法陣實際的位置走，換畫面比例也對得上
    private void LateUpdate()
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (registry == null)
            return;

        RectTransform center = registry.GetPointTransformById(9);
        if (center != null)
            shade.Center = LocalPoint(center);

        for (int i = 0; i < corners.Count; i++)
        {
            RectTransform point = registry.GetPointTransformById(corners[i].pointId);
            if (point != null)
                corners[i].root.localPosition = LocalPoint(point);
        }
    }

    private Vector2 LocalPoint(RectTransform point)
    {
        return transform.InverseTransformPoint(point.TransformPoint(point.rect.center));
    }

    private void BuildStaticContent()
    {
        RectTransform shadeRect = UiPaint.Node("Shade", transform);
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
        shadeRect.SetAsFirstSibling();
        shade = shadeRect.gameObject.AddComponent<UiSpotlight>();

        Color cream = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
        TextLine(315f, 56, UiPalette.Gold, "選一個角落");
        TextLine(403f, 31, cream, "這個角落會變成技能，每回合多出現 1 個技能。");
        TextLine(455f, 31, cream, "它不再是攻擊，過了中心也不會變成防禦。");
        TextLine(507f, 31, new Color32(0xFF, 0x8A, 0x75, 0xFF), "這一局不能再改回來。");
    }

    // 座標照 1920×1080 定稿圖；靠左、以畫面中線為基準，跟法陣一起置中
    private void TextLine(float designY, int size, Color color, string value)
    {
        RectTransform rect = UiPaint.Node("Text", transform, Vector2.zero, new Vector2(10f, size * 1.6f));
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(112f, 540f - designY);

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = value;
    }

    private void BuildCorners(GesturePointRegistry registry)
    {
        for (int i = 0; i < corners.Count; i++)
        {
            corners[i].root.gameObject.SetActive(false);
            Destroy(corners[i].root.gameObject);
        }

        corners.Clear();
        for (int pointId = 1; pointId <= 4; pointId++)
        {
            if (!registry.CanConvertCorner(pointId))
                continue;

            Corner corner = new Corner { pointId = pointId };
            corner.root = UiPaint.Node("Corner" + pointId, transform, Vector2.zero, new Vector2(CornerRadius * 2f, CornerRadius * 2f));
            corner.ring = UiShape.Create("Ring", corner.root);
            corner.label = SkillListPanelUI.Label("Label", corner.root, Vector2.zero, 30, UiPalette.Gold, TextAnchor.MiddleCenter,
                "第 " + (registry.SkillSlotCount + 1) + " 個\n技能", true);

            // 接點擊用的透明圓
            Image hit = corner.root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            Button button = corner.root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int id = pointId;
            button.onClick.AddListener(() =>
            {
                picked = id;
                RefreshCorners();
            });
            corners.Add(corner);
        }

        LateUpdate();
    }

    private void RefreshCorners()
    {
        for (int i = 0; i < corners.Count; i++)
        {
            bool isPicked = corners[i].pointId == picked;
            corners[i].ring.Set(UiShape.Circle(CornerRadius), new UiShape.Band(isPicked ? PickedColor : FrameColor, 8f),
                new UiShape.Band(isPicked ? new Color32(0x2A, 0x15, 0x08, 0xF0) : new Color32(0, 0, 0, 0)));
            corners[i].label.enabled = isPicked;
        }

        _confirmButton.interactable = picked != 0;
    }
}
