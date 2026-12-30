using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 用實際畫出來的字形置中：思源宋體的數字只靠「置中對齊」會偏上。
/// 靠左、靠右對齊時只修上下，另一個方向讓字形貼齊軸心。要加在 Outline 之前。
/// </summary>
[DisallowMultipleComponent]
public class UiOpticalCenter : BaseMeshEffect
{
    private readonly List<UIVertex> stream = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0 || !(graphic is Text text))
            return;

        stream.Clear();
        vh.GetUIVertexStream(stream);

        Vector2 min = stream[0].position;
        Vector2 max = min;
        foreach (UIVertex v in stream)
        {
            min = Vector2.Min(min, v.position);
            max = Vector2.Max(max, v.position);
        }

        Rect rect = text.rectTransform.rect;
        Vector3 shift = new Vector3(rect.center.x - (min.x + max.x) * 0.5f, rect.center.y - (min.y + max.y) * 0.5f, 0f);
        if (text.alignment == TextAnchor.MiddleLeft)
            shift.x = rect.xMin - min.x;
        else if (text.alignment == TextAnchor.MiddleRight)
            shift.x = rect.xMax - max.x;

        for (int i = 0; i < stream.Count; i++)
        {
            UIVertex v = stream[i];
            v.position += shift;
            stream[i] = v;
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(stream);
    }
}
