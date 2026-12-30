using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 壓暗整個畫面、只留一個圓形亮區：圓裡面淡淡一層，往外漸漸變成幾乎全黑。整塊都會擋住點擊。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class UiSpotlight : MaskableGraphic
{
    private const int Sides = 96;
    private const float Far = 4000f;

    [SerializeField] private float _radius = 515f;
    [SerializeField] private float _softness = 70f;
    [SerializeField] private Color32 _inside = new Color32(0x05, 0x04, 0x0C, 0x66);
    [SerializeField] private Color32 _outside = new Color32(0x05, 0x04, 0x0C, 0xF7);

    private Vector2 center;

    public Vector2 Center
    {
        set
        {
            if (value == center)
                return;

            center = value;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float[] radii = { 0f, _radius, _radius + _softness, Far };
        Color32[] colors = { _inside, _inside, _outside, _outside };
        for (int ring = 0; ring < radii.Length; ring++)
        {
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                vh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radii[ring], colors[ring], Vector2.zero);
            }
        }

        for (int ring = 0; ring < radii.Length - 1; ring++)
        {
            for (int i = 0; i < Sides; i++)
            {
                int a = ring * Sides + i;
                int b = ring * Sides + (i + 1) % Sides;
                vh.AddTriangle(a, b, b + Sides);
                vh.AddTriangle(a, b + Sides, a + Sides);
            }
        }
    }
}
