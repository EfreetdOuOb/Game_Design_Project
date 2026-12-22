using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 有立體感的面板底框（懸浮說明框用）。加在任何 UI 物件上就會畫出框，大小跟著 RectTransform。
/// 樣式（顏色、圓角、陰影寬度）在 Resources/Ui/PanelFrame.shader 的預設值。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiPanelFrame : MaskableGraphic
{
    private const string ShaderPath = "Ui/PanelFrame";
    // 外陰影畫在框外，網格要往外多留這麼多
    private const float ShadowMargin = 20f;

    private static Material sharedFrameMaterial;

    protected override void OnEnable()
    {
        if (sharedFrameMaterial == null)
        {
            Shader shader = Resources.Load<Shader>(ShaderPath);
            if (shader != null)
                sharedFrameMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        if (sharedFrameMaterial != null)
            material = sharedFrameMaterial;

        base.OnEnable();
        EnableSizeChannel();
    }

    protected override void OnTransformParentChanged()
    {
        base.OnTransformParentChanged();
        EnableSizeChannel();
        SetVerticesDirty();
    }

    protected override void OnCanvasHierarchyChanged()
    {
        base.OnCanvasHierarchyChanged();
        EnableSizeChannel();
    }

    // shader 靠 uv1 知道框的大小，Canvas 預設不傳
    private void EnableSizeChannel()
    {
        if (canvas != null)
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        // 動態建立的框在啟用當下可能還沒掛到 Canvas 底下，畫網格時再保險設一次
        EnableSizeChannel();

        Rect rect = GetPixelAdjustedRect();
        Vector2 center = rect.center;
        Vector2 half = rect.size * 0.5f;
        Vector2 outer = half + Vector2.one * ShadowMargin;

        for (int i = 0; i < 4; i++)
        {
            Vector2 local = new Vector2(i == 0 || i == 1 ? -outer.x : outer.x, i == 1 || i == 2 ? outer.y : -outer.y);
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = center + local;
            vertex.color = color;
            vertex.uv0 = local;
            vertex.uv1 = half;
            vh.AddVert(vertex);
        }

        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }
}
