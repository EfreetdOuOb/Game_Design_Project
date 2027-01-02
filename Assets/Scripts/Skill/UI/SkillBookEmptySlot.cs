using UnityEngine;

/// <summary>編排頁上場區的空格：備用的技能拖到這裡就上場。由 <see cref="SkillListPanelUI"/> 用程式建立。</summary>
public class SkillBookEmptySlot : MonoBehaviour
{
    private GameObject ring;

    public static SkillBookEmptySlot Attach(RectTransform node, float radius)
    {
        SkillBookEmptySlot slot = node.gameObject.AddComponent<SkillBookEmptySlot>();
        UiShape circle = UiShape.Create("Ring", node);
        circle.Set(UiShape.Circle(radius + 6f), new UiShape.Band(UiPaint.Hex(0xC4141E), 5f), new UiShape.Band(new Color32(0, 0, 0, 0)));
        slot.ring = circle.gameObject;
        slot.ring.SetActive(false);
        return slot;
    }

    public void SetRing(bool show) => ring.SetActive(show);
}
