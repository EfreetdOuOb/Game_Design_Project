using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 編排頁的一格技能：圖示、名稱、流派、「新」「已強化」標記和紅框。由 <see cref="SkillListPanelUI"/> 用程式建立。
/// 點擊和拖曳都交給面板決定要做什麼。
/// </summary>
public class SkillBookTile : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public string SkillId { get; private set; }
    public bool InLineup { get; private set; }
    public Sprite Icon { get; private set; }
    public float Diameter { get; private set; }

    private SkillListPanelUI panel;
    private CanvasGroup group;
    private GameObject ring;

    public static SkillBookTile Create(SkillListPanelUI panel, Transform parent, Vector2 position, float width,
        float diameter, SkillDefinition skill, bool inLineup, bool isNew, bool upgraded)
    {
        RectTransform rect = SkillListPanelUI.Node("Tile_" + skill.skillId, parent, position, new Vector2(width, diameter));
        SkillBookTile tile = rect.gameObject.AddComponent<SkillBookTile>();
        tile.panel = panel;
        tile.SkillId = skill.skillId;
        tile.InLineup = inLineup;
        tile.Icon = skill.icon;
        tile.Diameter = diameter;
        tile.group = rect.gameObject.AddComponent<CanvasGroup>();
        tile.Build(width, skill, isNew, upgraded);
        return tile;
    }

    public void SetRing(bool show)
    {
        ring.SetActive(show);
    }

    /// <summary>拖走時原位變淡</summary>
    public void SetFaded(bool faded)
    {
        group.alpha = faded ? 0.35f : 1f;
    }

    public void Punch()
    {
        transform.DOKill(true);
        transform.DOPunchScale(Vector3.one * 0.18f, 0.28f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
    }

    private void Build(float width, SkillDefinition skill, bool isNew, bool upgraded)
    {
        float radius = Diameter * 0.5f;

        // 看不見的點擊範圍：圖示到流派文字
        RectTransform hit = SkillListPanelUI.LocalNode("Hit", transform, new Vector2(0f, -30f), new Vector2(width - 8f, Diameter + 72f));
        hit.gameObject.AddComponent<Image>().color = Color.clear;

        UiShape circle = UiShape.Create("Ring", transform);
        circle.Set(UiShape.Circle(radius + 10f), new UiShape.Band(UiPaint.Hex(0xC4141E), 5f), new UiShape.Band(new Color32(0, 0, 0, 0)));
        ring = circle.gameObject;
        ring.SetActive(false);

        RectTransform iconRect = SkillListPanelUI.LocalNode("Icon", transform, Vector2.zero, new Vector2(Diameter, Diameter));
        Image image = iconRect.gameObject.AddComponent<Image>();
        image.sprite = skill.icon;
        image.enabled = skill.icon != null;
        image.preserveAspect = true;
        image.raycastTarget = false;

        float nameY = -radius - 24f;
        int nameSize = Diameter > 100f ? 28 : 26;
        SkillListPanelUI.Label("Name", transform, new Vector2(0f, nameY), nameSize, SkillListPanelUI.InkColor,
            TextAnchor.MiddleCenter, skill.displayName, true);
        SkillListPanelUI.Label("Archetype", transform, new Vector2(0f, nameY - 28f), 19, SkillListPanelUI.BrownColor,
            TextAnchor.MiddleCenter, SkillArchetypes.DisplayName(skill.archetype), true);

        if (isNew)
            Tag("NewTag", new Vector2(radius - 8f, radius - 9f), new Vector2(38f, 34f), 24, UiPaint.Hex(0xC9101C), UiPaint.Hex(0xFFF6E6), "新");
        if (upgraded)
            Tag("UpgradedTag", new Vector2(-radius + 4f, radius - 9f), new Vector2(72f, 30f), 20, UiPaint.Hex(0xD6A360), UiPaint.Hex(0x2A1D0E), "已強化");
    }

    private void Tag(string tagName, Vector2 position, Vector2 size, int fontSize, Color fill, Color textColor, string text)
    {
        RectTransform rect = SkillListPanelUI.LocalNode(tagName, transform, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = fill;
        image.raycastTarget = false;
        SkillListPanelUI.Label("Label", rect, new Vector2(0f, 1f), fontSize, textColor, TextAnchor.MiddleCenter, text, true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging)
            panel.Select(SkillId);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        panel.BeginDrag(this, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        panel.Drag(this, eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        panel.EndDrag(this, eventData);
    }
}
