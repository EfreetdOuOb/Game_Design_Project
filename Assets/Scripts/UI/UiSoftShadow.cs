using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 全遊戲戰鬥 UI 和左上、右上圖示共用的淡陰影：深藍紫、往右下錯開一點、邊緣稍微糊。
/// 做法是把圖形本身畫五份淡的墊在底下，不需要另外的圖。
/// </summary>
[DisallowMultipleComponent]
public class UiSoftShadow : BaseMeshEffect
{
    private const float Opacity = 0.34f;
    private const float Blur = 1.5f;
    private static readonly Vector2 Shift = new Vector2(2.3f, -4.6f);   // 1920 寬畫布的單位
    private static readonly Color32 Ink = new Color32(0x12, 0x0C, 0x2B, 0xFF);

    private static readonly Vector2[] Taps =
    {
        Vector2.zero, new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f)
    };

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0)
            return;

        List<UIVertex> stream = new List<UIVertex>();
        vh.GetUIVertexStream(stream);

        // 物件本身有縮放時，錯開的距離還是要跟畫布一樣
        Canvas canvas = graphic.canvas;
        float canvasScale = canvas != null ? canvas.rootCanvas.transform.lossyScale.x : 1f;
        float scale = Mathf.Abs(transform.lossyScale.x) > 0.0001f ? canvasScale / transform.lossyScale.x : 1f;

        float each = 1f - Mathf.Pow(1f - Opacity, 1f / Taps.Length);
        List<UIVertex> result = new List<UIVertex>(stream.Count * (Taps.Length + 1));
        foreach (Vector2 tap in Taps)
        {
            Vector3 offset = (Shift + tap * Blur) * scale;
            for (int i = 0; i < stream.Count; i++)
            {
                UIVertex vertex = stream[i];
                vertex.position += offset;
                Color32 tint = Ink;
                tint.a = (byte)Mathf.RoundToInt(each * vertex.color.a);
                vertex.color = tint;
                result.Add(vertex);
            }
        }

        result.AddRange(stream);
        vh.Clear();
        vh.AddUIVertexTriangleStream(result);
    }
}
