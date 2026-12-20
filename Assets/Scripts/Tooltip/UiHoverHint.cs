using UnityEngine;

/// <summary>
/// 游標移到這個介面物件上時顯示一個懸浮說明，標題和說明直接在 Inspector 填。
/// 給只有圖示、沒有字的按鈕用（例如左上角的地圖、技能書按鈕）。
/// 顯示方式和戰鬥中的其他懸浮說明一樣，由 <see cref="TooltipSystem"/> 負責。
/// </summary>
[DisallowMultipleComponent]
public class UiHoverHint : MonoBehaviour
{
    [SerializeField] private string _title;
    [TextArea(2, 4)]
    [SerializeField] private string _description;

    private void Awake()
    {
        TooltipTrigger.Attach(gameObject, BuildContent);
    }

    private TooltipContent BuildContent()
    {
        return new TooltipContent(_title).Line(_description);
    }
}
