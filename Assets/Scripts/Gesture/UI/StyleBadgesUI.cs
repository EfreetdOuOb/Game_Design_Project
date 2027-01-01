using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 已開放的流派動作：玩家血量環右邊的小牌子（流派名加菱形，平常是空框，這一筆觸發時閃一下變亮金，出招結束變回空框），滑過有說明。
/// 由 <see cref="ui_thread"/> 自動掛在血量環上。
/// </summary>
public class StyleBadgesUI : MonoBehaviour
{
    public const int Slots = 3;
    private const float Width = 112f;
    private const float Height = 40f;
    private const float Spacing = 120f;
    private static readonly Vector2 First = new Vector2(200f, -56f);

    private static readonly Color32 Brown = new Color32(0x2A, 0x10, 0x06, 0xFF);
    private static readonly Color32 Frame = new Color32(0x5A, 0x3C, 0x1C, 0xFF);
    private static readonly Color32 Copper = new Color32(0xD9, 0xA4, 0x5F, 0xFF);
    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 Cream = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    private class Badge
    {
        public GameObject root;
        public Text label;
        public UiShape plate;
        public UiShape gem;
        public SkillArchetype style;
        public bool lit;
    }

    private readonly List<Badge> badges = new List<Badge>();
    private ui_thread input;
    private int painted = -1;

    public void Bind(ui_thread owner)
    {
        input = owner;
    }

    /// <summary>某個流派的牌子；沒有開放是 null（教學高亮用）</summary>
    public RectTransform BadgeRect(SkillArchetype style)
    {
        foreach (Badge badge in badges)
        {
            if (badge.style == style && badge.root.activeSelf)
                return (RectTransform)badge.root.transform;
        }

        return null;
    }

    private void Update()
    {
        if (input == null)
            return;

        SkillArchetype open = StyleActions.Open;
        SkillArchetype lit = input.IsStrokeInPlay ? input.UsedStyles : SkillArchetype.None;
        int state = (int)open | ((int)lit << 8);
        if (state == painted)
            return;

        painted = state;
        int shown = 0;
        foreach (SkillArchetype style in SkillArchetypes.All)
        {
            if ((open & style) == 0 || shown >= Slots)
                continue;

            if (shown == badges.Count)
                badges.Add(CreateBadge(shown));

            Badge badge = badges[shown++];
            badge.root.SetActive(true);
            badge.style = style;
            badge.label.text = SkillArchetypes.DisplayName(style);
            SetLit(badge, (lit & style) != 0);
        }

        for (int i = shown; i < badges.Count; i++)
            badges[i].root.SetActive(false);
    }

    // 沒觸發是空框；觸發的那一刻整塊彈一下、菱形和外框變亮金
    private static void SetLit(Badge badge, bool lit)
    {
        badge.plate.Paint(new UiShape.Band(Frame, 2f), new UiShape.Band(lit ? Gold : Copper, 3f), new UiShape.Band(Brown));
        badge.gem.Paint(new UiShape.Band(lit ? Brown : Copper, 2.5f), new UiShape.Band(lit ? Gold : Clear));

        if (lit && !badge.lit)
        {
            Transform plate = badge.plate.transform;
            plate.DOKill(true);
            plate.DOPunchScale(Vector3.one * 0.25f, 0.35f, 6, 0.6f).SetLink(badge.root);
        }

        badge.lit = lit;
    }

    private Badge CreateBadge(int index)
    {
        UiShape plate = UiShape.Create("StyleBadge", transform);
        plate.rectTransform.sizeDelta = new Vector2(Width, Height);
        plate.rectTransform.anchoredPosition = First + Vector2.right * Spacing * index;
        plate.raycastTarget = true;
        plate.Set(UiShape.Hexagon(Width, Height, 14f, 4f),
            new UiShape.Band(Frame, 2f), new UiShape.Band(Copper, 3f), new UiShape.Band(Brown));
        plate.gameObject.AddComponent<UiSoftShadow>();

        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.layer = plate.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(plate.transform, false);
        rect.anchoredPosition = new Vector2(-12f, 0f);
        rect.sizeDelta = new Vector2(Width - 30f, Height);
        Text text = go.GetComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = 22;
        text.color = Cream;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        UiShape gem = UiShape.Create("Gem", plate.transform);
        gem.rectTransform.anchoredPosition = new Vector2(28f, 0f);
        gem.Set(new[] { new Vector2(-9f, 0f), new Vector2(0f, -11f), new Vector2(9f, 0f), new Vector2(0f, 11f) },
            new UiShape.Band(Copper, 2.5f), new UiShape.Band(Clear));

        Badge badge = new Badge { root = plate.gameObject, label = text, plate = plate, gem = gem };
        TooltipTrigger.Attach(plate.gameObject, () =>
        {
            TooltipContent content = new TooltipContent(SkillArchetypes.DisplayName(badge.style) + "動作")
                .Line(StyleActions.Rule(badge.style));
            content.Line(TooltipText.Dim(badge.lit ? "這一筆已觸發" : "這一筆還沒觸發"));
            return content;
        });
        return badge;
    }
}
