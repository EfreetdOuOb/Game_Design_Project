using UnityEngine;

/// <summary>
/// 讓子物件直接照定稿圖的座標排版：整塊依畫面寬度縮放，畫面太扁時再縮小到放得下。
/// 掛在錨點置中的物件上，原點＝版面的中心點。
/// </summary>
[ExecuteAlways]
public class UiDesignLayout : MonoBehaviour
{
    [Tooltip("定稿圖的寬高")]
    [SerializeField] private Vector2 _design = new Vector2(2576f, 1449f);
    [Tooltip("版面中心點距定稿圖上緣多遠")]
    [SerializeField] private float _originFromTop = 590f;

    private void OnEnable()
    {
        Apply();
    }

    private void Update()
    {
        Apply();
    }

    private void Apply()
    {
        if (!(transform.parent is RectTransform area) || area.rect.width <= 0f)
            return;

        float scale = Mathf.Min(area.rect.width / _design.x, area.rect.height / _design.y);
        var rect = (RectTransform)transform;
        rect.localScale = new Vector3(scale, scale, 1f);
        rect.anchoredPosition = new Vector2(0f, (_design.y * 0.5f - _originFromTop) * scale);
    }
}
