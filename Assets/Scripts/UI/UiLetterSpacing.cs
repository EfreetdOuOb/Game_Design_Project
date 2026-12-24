using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>舊版 Text 加寬字距。只給單行、置中對齊、沒有用 rich text 的標題用。</summary>
public class UiLetterSpacing : BaseMeshEffect
{
    [SerializeField] private float _spacing = 8f;

    private readonly List<UIVertex> vertices = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive())
            return;

        vertices.Clear();
        vh.GetUIVertexStream(vertices);

        // 每個字是 6 個頂點
        int count = vertices.Count / 6;
        for (int i = 0; i < count; i++)
        {
            float shift = (i - (count - 1) * 0.5f) * _spacing;
            for (int v = i * 6; v < i * 6 + 6; v++)
            {
                UIVertex vertex = vertices[v];
                vertex.position.x += shift;
                vertices[v] = vertex;
            }
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(vertices);
    }
}
