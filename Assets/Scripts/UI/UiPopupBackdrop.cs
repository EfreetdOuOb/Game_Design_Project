using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 彈窗背景：整片壓暗，同時擋住後面的點擊。
/// 放在彈窗面板的第一個子物件、撐滿畫面。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiPopupBackdrop : MaskableGraphic
{
    [Tooltip("背景壓暗多少；顏色用上面的 Color")]
    [SerializeField, Range(0f, 1f)] private float _dim = 0.75f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        Rect area = rectTransform.rect;
        Color32 shade = new Color(color.r, color.g, color.b, _dim * color.a);

        vh.Clear();
        vh.AddVert(new Vector3(area.xMin, area.yMin), shade, Vector2.zero);
        vh.AddVert(new Vector3(area.xMin, area.yMax), shade, Vector2.zero);
        vh.AddVert(new Vector3(area.xMax, area.yMax), shade, Vector2.zero);
        vh.AddVert(new Vector3(area.xMax, area.yMin), shade, Vector2.zero);
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }
}
