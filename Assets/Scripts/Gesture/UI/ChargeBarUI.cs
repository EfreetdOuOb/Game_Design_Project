using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 法陣下緣的重抽、充能格、加倍。由 <see cref="ui_thread"/> 自動掛上。
/// </summary>
public class ChargeBarUI : MonoBehaviour
{
    private const float BarY = -470f;
    private const float BarHeight = 69f;
    private const float Tip = 23f;

    private static readonly Color32 Brown = new Color32(0x2A, 0x10, 0x06, 0xFF);
    private static readonly Color32 BoostFill = new Color32(0x65, 0x43, 0x1A, 0xFF);
    private static readonly Color32 ArmedFill = new Color32(0x8B, 0x5E, 0x22, 0xFF);
    private static readonly Color32 Frame = new Color32(0x5A, 0x3C, 0x1C, 0xFF);
    private static readonly Color32 Copper = new Color32(0xD9, 0xA4, 0x5F, 0xFF);
    private static readonly Color32 Gold = new Color32(0xFF, 0xC2, 0x1A, 0xFF);
    private static readonly Color32 DisabledFrame = new Color32(0x7F, 0x74, 0x61, 0xFF);
    private static readonly Color32 DisabledFill = new Color32(0x4A, 0x42, 0x36, 0xFF);
    private static readonly Color32 Ink = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    private static readonly Color32 DimInk = new Color32(0x8B, 0x81, 0x72, 0xFF);
    private static readonly Color32 GemLight = new Color32(0xE0, 0x8C, 0xF2, 0xFF);
    private static readonly Color32 GemDark = new Color32(0xA8, 0x3C, 0xD0, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    /// <summary>底下的一顆六角按鈕：滑過亮金框，不能按時變灰（說明照樣看得到）</summary>
    private class Key : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action clicked;
        public UiShape shape;
        public Image icon;
        public bool Hovered { get; private set; }

        // 按下的事件要留在按鈕上，不能往上傳給法陣
        public void OnPointerDown(PointerEventData eventData) { }
        public void OnPointerClick(PointerEventData eventData) => clicked?.Invoke();
        public void OnPointerEnter(PointerEventData eventData) => Hovered = true;
        public void OnPointerExit(PointerEventData eventData) => Hovered = false;
        private void OnDisable() => Hovered = false;
    }

    private ui_thread input;
    private PlayerCharge charge;
    private Key reroll;
    private Key boost;
    private Key meter;
    private readonly UiShape[] gems = new UiShape[PlayerCharge.Max];
    private readonly UiShape[] shines = new UiShape[PlayerCharge.Max];
    private int paintedState = -1;

    public void Bind(ui_thread owner, PlayerCharge playerCharge)
    {
        input = owner;
        charge = playerCharge;

        reroll = CreateKey("RerollButton", -182f, 143f, () => input.TryReroll());
        reroll.icon = CreateIcon(reroll.shape.rectTransform, CombatUiSprites.Reroll, 44f);
        meter = CreateKey("ChargeMeter", 0f, 161f, null);
        for (int i = 0; i < gems.Length; i++)
            CreateGem(i, meter.shape.rectTransform, (i - 1) * 41f);
        boost = CreateKey("BoostButton", 181f, 143f, () => input.TryToggleBoost());
        boost.icon = CreateIcon(boost.shape.rectTransform, CombatUiSprites.DoubleChevron, 42f);

        TooltipTrigger.Attach(meter.gameObject, () => new TooltipContent("充能")
            .Line("充能 " + charge.Current + "／" + PlayerCharge.Max + "。九個點全部連到，得 1 格。每場戰鬥重新累積。"));
        TooltipTrigger.Attach(reroll.gameObject, () =>
        {
            TooltipContent content = new TooltipContent("重抽").Line("用 1 格充能，重新排列法陣上的技能。");
            if (charge.Current < PlayerCharge.RerollCost)
                content.Line(TooltipText.Dim("充能不夠"));
            return content;
        });
        TooltipTrigger.Attach(boost.gameObject, () =>
        {
            TooltipContent content = new TooltipContent("加倍")
                .Line("用 3 格充能，這一筆的傷害和護盾變成 2 倍。")
                .Line("韌性和狀態層數不變。")
                .Line("畫線前再按一次可以取消。");
            if (charge.Current < PlayerCharge.BoostCost)
                content.Line(TooltipText.Dim("還差 " + (PlayerCharge.BoostCost - charge.Current) + " 格"));
            return content;
        });
    }

    /// <summary>選角落時整排藏起來</summary>
    public void SetVisible(bool visible)
    {
        reroll?.gameObject.SetActive(visible);
        meter?.gameObject.SetActive(visible);
        boost?.gameObject.SetActive(visible);
    }

    private void Update()
    {
        if (charge == null)
            return;

        // 格子不夠、或現在不能按（準備、畫線中、出招中）都變灰；加倍已經按下預備的保持亮金
        bool usable = input.CanUseCharge;
        bool canReroll = usable && charge.Current >= PlayerCharge.RerollCost;
        bool canBoost = usable && charge.Current >= PlayerCharge.BoostCost;
        bool armed = charge.BoostArmed;

        int state = charge.Current
            | (canReroll ? 1 << 3 : 0) | (canBoost ? 1 << 4 : 0) | (armed ? 1 << 5 : 0)
            | (reroll.Hovered ? 1 << 6 : 0) | (boost.Hovered ? 1 << 7 : 0);
        if (state == paintedState)
            return;

        paintedState = state;
        PaintKey(reroll, canReroll, Brown, false);
        PaintKey(boost, canBoost, armed ? ArmedFill : BoostFill, armed);
        // 充滿時稍微亮起來：金框、底色亮一階
        bool filled = charge.Current >= PlayerCharge.Max;
        Frames(meter.shape, armed || filled ? Gold : Copper, filled ? BoostFill : Brown, armed);

        for (int i = 0; i < gems.Length; i++)
        {
            bool full = i < charge.Current;
            gems[i].Paint(new UiShape.Band(armed ? Gold : Copper, 3f), new UiShape.Band(full ? GemDark : Clear));
            shines[i].gameObject.SetActive(full);
        }
    }

    private static void PaintKey(Key key, bool enabled, Color32 fill, bool armed)
    {
        if (!enabled && !armed)
        {
            Frames(key.shape, DisabledFrame, DisabledFill, false);
            key.icon.color = DimInk;
            return;
        }

        Frames(key.shape, armed || key.Hovered ? Gold : Copper, fill, armed);
        key.icon.color = Ink;
    }

    private static void Frames(UiShape shape, Color32 border, Color32 fill, bool armed)
    {
        shape.Paint(new UiShape.Band(Frame, 3f), new UiShape.Band(border, armed ? 6f : 4f), new UiShape.Band(fill));
    }

    private Key CreateKey(string keyName, float x, float width, Action onClick)
    {
        UiShape shape = UiShape.Create(keyName, transform);
        shape.rectTransform.sizeDelta = new Vector2(width, BarHeight);
        shape.rectTransform.anchoredPosition = new Vector2(x, BarY);
        shape.raycastTarget = true;
        shape.Set(UiShape.Hexagon(width, BarHeight, Tip, 5f),
            new UiShape.Band(Frame, 3f), new UiShape.Band(Copper, 4f), new UiShape.Band(Brown));
        shape.gameObject.AddComponent<UiSoftShadow>();

        Key key = shape.gameObject.AddComponent<Key>();
        key.shape = shape;
        key.clicked = onClick;
        return key;
    }

    private static Image CreateIcon(RectTransform parent, Sprite sprite, float size)
    {
        GameObject go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(size, size);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private void CreateGem(int index, RectTransform parent, float x)
    {
        gems[index] = UiShape.Create("Gem", parent);
        gems[index].rectTransform.anchoredPosition = new Vector2(x, 0f);
        gems[index].Set(new[] { new Vector2(-14f, 0f), new Vector2(0f, -18f), new Vector2(14f, 0f), new Vector2(0f, 18f) },
            new UiShape.Band(Copper, 3f), new UiShape.Band(Clear));

        // 左半邊亮一階
        shines[index] = UiShape.Create("Shine", gems[index].transform);
        shines[index].Set(new[] { new Vector2(-10f, 0f), new Vector2(0f, -13f), new Vector2(0f, 13f) },
            new UiShape.Band(GemLight));
    }
}
