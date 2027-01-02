using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「先點選、再按確定」用的確定按鈕：照畫面上原有的按鈕（略過、離開、返回）複製一顆，兩顆並排。
/// 沒有選東西之前是灰的；收起來時原本那顆回到中間。
/// </summary>
public class UiConfirmPair
{
    private const float Offset = 185f;

    private readonly Button neighbor;
    private readonly float homeX;

    public Button Button { get; }
    public RectTransform Rect => (RectTransform)Button.transform;

    public UiConfirmPair(Button neighbor, UnityEngine.Events.UnityAction onConfirm)
    {
        this.neighbor = neighbor;
        homeX = ((RectTransform)neighbor.transform).anchoredPosition.x;

        Button = Object.Instantiate(neighbor, neighbor.transform.parent);
        Button.name = "ConfirmButton";
        // 複製來的按鈕帶著原本在場景上接好的事件，整個換掉
        Button.onClick = new Button.ButtonClickedEvent();
        Button.onClick.AddListener(onConfirm);
        Text label = Button.GetComponentInChildren<Text>(true);
        if (label != null)
            label.text = "確定";
        Button.gameObject.SetActive(false);
    }

    /// <param name="show">要不要有確定按鈕</param>
    /// <param name="ready">已經選了東西，可以按</param>
    public void Set(bool show, bool ready)
    {
        bool paired = show && neighbor.gameObject.activeSelf;
        MoveX((RectTransform)neighbor.transform, paired ? homeX - Offset : homeX);
        MoveX(Rect, paired ? homeX + Offset : homeX);
        Button.gameObject.SetActive(show);
        Button.interactable = ready;
    }

    private static void MoveX(RectTransform rect, float x)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
    }
}
