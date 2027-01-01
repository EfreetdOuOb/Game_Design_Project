using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 角落要不要換成技能：畫面壓暗，左右並排「轉換為技能」和「維持原狀」的法陣，點一張選取、按「確定」才定案。一定要選。
/// 教學中只能選「轉換」。由 <see cref="GameFlowController.ChooseCorner"/> 打開。掛在鋪滿畫面的物件上，除了按鈕以外的內容都用程式建。
/// </summary>
public class CornerPickPanelUI : MonoBehaviour
{
    [Tooltip("「確定」")]
    [SerializeField] private Button _confirmButton;

    private class Card
    {
        public CornerChoice choice;
        public RectTransform root;
        public UiShape frame;
        public Button button;
    }

    private static readonly Color32 FrameColor = new Color32(0xD8, 0xA7, 0x66, 0xFF);
    private static readonly Color32 PickedColor = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 CardColor = new Color32(0x1E, 0x12, 0x0A, 0xF2);
    private static readonly Color32 PickedCardColor = new Color32(0x3A, 0x22, 0x0C, 0xFA);
    private static readonly Color32 NodeColor = new Color32(0x0E, 0x09, 0x14, 0xFF);
    private static readonly Color32 Cream = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    private static readonly Color32 Warning = new Color32(0xFF, 0x8A, 0x75, 0xFF);

    private const float CardWidth = 660f;
    private const float CardHeight = 690f;
    private const float CardX = 365f;
    private const float CardY = 5f;
    // 小法陣：中心在卡片裡的高度、點與點的間距
    private const float BoardY = 85f;
    private const float Step = 128f;

    private readonly List<Card> cards = new List<Card>();
    private GameObject content;
    private CornerChoice picked;
    private bool swapOnly;
    private Action done;

    private void Awake()
    {
        _confirmButton.onClick.AddListener(Confirm);
    }

    /// <summary>教學高亮用：「轉換為技能」那張卡</summary>
    public RectTransform SwapCardRect => cards.Count > 0 ? cards[0].root : null;

    public RectTransform ConfirmRect => (RectTransform)_confirmButton.transform;

    /// <returns>這一局已經選過、或畫面開著時是 false</returns>
    public bool TryOpen(Action onPicked)
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (registry == null || registry.Choice != CornerChoice.None || gameObject.activeSelf)
            return false;

        done = onPicked;
        picked = CornerChoice.None;
        swapOnly = TutorialDirector.Instance != null;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Build();
        Refresh();
        return true;
    }

    /// <summary>不選直接收掉（只有重新開始一局時用）</summary>
    public void Close()
    {
        if (!gameObject.activeSelf)
            return;

        done = null;
        gameObject.SetActive(false);
    }

    // 畫面開著時跳過教學，另一張卡要能選回來
    private void Update()
    {
        if (!swapOnly || TutorialDirector.Instance != null)
            return;

        swapOnly = false;
        Refresh();
    }

    private void Confirm()
    {
        if (!GesturePointRegistry.Instance.TryChooseCorner(picked))
            return;

        Action callback = done;
        Close();
        callback?.Invoke();
    }

    // 數字每次打開都不一樣（冥想強化過），整個重建
    private void Build()
    {
        if (content != null)
        {
            content.SetActive(false);
            Destroy(content);
        }

        cards.Clear();
        RectTransform root = UiPaint.Node("Content", transform);
        Stretch(root);
        root.SetAsFirstSibling();
        content = root.gameObject;

        // 整個畫面壓暗，也擋掉底下的點擊
        Image shade = content.AddComponent<Image>();
        shade.color = new Color(0.03f, 0.02f, 0.05f, 0.93f);

        SkillListPanelUI.Label("Title", root, new Vector2(0f, 430f), 60, UiPalette.Gold, TextAnchor.MiddleCenter,
            "是否將一個角落轉換為技能？", true);

        GestureCombatActionHandler handler = FindAnyObjectByType<GestureCombatActionHandler>(FindObjectsInactive.Include);
        int attack = handler != null && handler.self != null ? handler.self.EffectiveAttackPower : 0;
        int defense = handler != null && handler.self != null ? handler.self.EffectiveDefensePower : 0;
        ModeSwitchImageController icons = FindAnyObjectByType<ModeSwitchImageController>(FindObjectsInactive.Include);
        Sprite attackIcon = icons != null ? icons.attackSprite : null;
        int bonus = GesturePointRegistry.KeptCornerBonus;

        RectTransform swap = AddCard(root, CornerChoice.Swap, -CardX, "轉換為技能");
        AddBoard(swap, attackIcon, true);
        Line(swap, -140f, 30, Cream, "每回合隨機將 1 個角落轉換為技能。");
        Line(swap, -188f, 30, Cream, "該角落於當回合無法攻擊或防禦。");
        Line(swap, -262f, 28, FrameColor, "適合以技能為主要輸出的組合。");

        RectTransform keep = AddCard(root, CornerChoice.Keep, CardX, "維持原狀");
        AddBoard(keep, attackIcon, false);
        Line(keep, -140f, 30, Cream, "四個角落的傷害與護盾各 +" + bonus + "。");
        Line(keep, -188f, 30, Cream,
            "傷害 " + attack + " → " + Up(attack + bonus) + "　護盾 " + defense + " → " + Up(defense + bonus));
        Line(keep, -262f, 28, FrameColor, "適合以攻擊點與防禦點為主的組合。");

        SkillListPanelUI.Label("Warning", root, new Vector2(0f, -385f), 34, Warning, TextAnchor.MiddleCenter,
            "本局僅能選擇一次，確定後無法變更。", true);

        RectTransform confirm = (RectTransform)_confirmButton.transform;
        confirm.anchorMin = confirm.anchorMax = confirm.pivot = new Vector2(0.5f, 0.5f);
        confirm.anchoredPosition = new Vector2(0f, -463f);
        Text label = _confirmButton.GetComponentInChildren<Text>(true);
        if (label != null)
            label.text = "確定";
    }

    private static string Up(int value) => "<color=#FFC21A>" + value + "</color>";

    private RectTransform AddCard(RectTransform parent, CornerChoice choice, float x, string title)
    {
        Card card = new Card { choice = choice };
        card.root = UiPaint.Node(choice.ToString(), parent, new Vector2(x, CardY), new Vector2(CardWidth, CardHeight));
        card.frame = UiShape.Create("Frame", card.root);
        card.root.gameObject.AddComponent<CanvasGroup>();

        Image hit = card.root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        card.button = card.root.gameObject.AddComponent<Button>();
        card.button.transition = Selectable.Transition.None;
        card.button.onClick.AddListener(() =>
        {
            picked = choice;
            Refresh();
        });
        cards.Add(card);

        Line(card.root, 298f, 46, UiPalette.Gold, title);
        return card.root;
    }

    // 點 5～8 是技能、9 是中心、四個角落照選項畫
    private static void AddBoard(RectTransform card, Sprite attackIcon, bool swapped)
    {
        Vector2 center = new Vector2(0f, BoardY);
        UiPaint.Create("Lines", card, paint =>
        {
            Color32 line = UiPaint.Fade(FrameColor, 0.45f);
            Vector2[] square =
            {
                center + new Vector2(-Step, Step), center + new Vector2(Step, Step),
                center + new Vector2(Step, -Step), center + new Vector2(-Step, -Step)
            };
            paint.Line(line, 4f, square, true);
            paint.Line(line, 4f, new[] { square[0], square[2] });
            paint.Line(line, 4f, new[] { square[1], square[3] });
            paint.Line(line, 4f, new[] { center + new Vector2(0f, Step), center + new Vector2(0f, -Step) });
            paint.Line(line, 4f, new[] { center + new Vector2(-Step, 0f), center + new Vector2(Step, 0f) });
        });

        Dot(card, center, 28f, FrameColor);
        SkillNode(card, center + new Vector2(0f, Step), FrameColor);
        SkillNode(card, center + new Vector2(Step, 0f), FrameColor);
        SkillNode(card, center + new Vector2(0f, -Step), FrameColor);
        SkillNode(card, center + new Vector2(-Step, 0f), FrameColor);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                Vector2 position = center + new Vector2(x * Step, y * Step);
                if (swapped && x > 0 && y > 0)
                {
                    SkillNode(card, position, PickedColor);
                    SkillListPanelUI.Label("Moves", card, position + new Vector2(112f, 0f), 24, PickedColor,
                        TextAnchor.MiddleCenter, "每回合\n輪替", true);
                    continue;
                }

                Dot(card, position, 46f, FrameColor);
                if (attackIcon != null)
                {
                    RectTransform iconRect = UiPaint.Node("Icon", card, position, new Vector2(70f, 70f));
                    Image image = iconRect.gameObject.AddComponent<Image>();
                    image.sprite = attackIcon;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                }

                if (!swapped)
                    SkillListPanelUI.Label("Bonus", card, position + new Vector2(x * 74f, 0f), 34, PickedColor,
                        TextAnchor.MiddleCenter, "+" + GesturePointRegistry.KeptCornerBonus, true);
            }
        }
    }

    private static void SkillNode(RectTransform card, Vector2 position, Color32 edge)
    {
        Dot(card, position, 46f, edge);
        SkillListPanelUI.Label("Skill", card, position, 28, edge, TextAnchor.MiddleCenter, "技能", true);
    }

    private static void Dot(RectTransform card, Vector2 position, float radius, Color32 edge)
    {
        RectTransform rect = UiPaint.Node("Node", card, position, new Vector2(radius * 2f, radius * 2f));
        UiShape shape = UiShape.Create("Disc", rect);
        shape.Set(UiShape.Circle(radius), new UiShape.Band(edge, 5f), new UiShape.Band(NodeColor));
    }

    private static void Line(RectTransform card, float y, int size, Color color, string value)
    {
        Text text = SkillListPanelUI.Label("Line", card, new Vector2(0f, y), size, color, TextAnchor.MiddleCenter, value, true);
        text.supportRichText = true;
    }

    private void Refresh()
    {
        float w = CardWidth * 0.5f;
        float h = CardHeight * 0.5f;
        Vector2[] outline = UiShape.Rounded(new[]
        {
            new Vector2(-w, h), new Vector2(w, h), new Vector2(w, -h), new Vector2(-w, -h)
        }, 28f);

        foreach (Card card in cards)
        {
            bool locked = swapOnly && card.choice != CornerChoice.Swap;
            card.button.interactable = !locked;
            card.root.GetComponent<CanvasGroup>().alpha = locked ? 0.4f : 1f;

            bool isPicked = card.choice == picked;
            card.frame.Set(outline, new UiShape.Band(isPicked ? PickedColor : FrameColor, isPicked ? 10f : 4f),
                new UiShape.Band(isPicked ? PickedCardColor : CardColor));
        }

        _confirmButton.interactable = picked != CornerChoice.None;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
