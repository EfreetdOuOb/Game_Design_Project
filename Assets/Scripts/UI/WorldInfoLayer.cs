using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 場景裡給玩家看的資訊（敵人的血條、意圖、狀態、目標箭頭、傷害跳字）放在 WorldInfo 圖層。
/// 渲染器（Settings/PC_Renderer 的 WorldInfoOnTop）把這個圖層留到最後畫、不做深度測試，
/// 鏡頭前面的角色模型才不會把它蓋住。掛在資訊的根物件上，之後才生出來的圖示也會一起歸到這層。
/// </summary>
[DisallowMultipleComponent]
public class WorldInfoLayer : MonoBehaviour
{
    private const string LayerName = "WorldInfo";

    private readonly List<Transform> children = new List<Transform>();

    /// <summary>把物件和它底下全部歸到資訊圖層</summary>
    public static void Apply(GameObject root)
    {
        int layer = LayerMask.NameToLayer(LayerName);
        if (layer < 0)
            return;

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = layer;
    }

    private void LateUpdate()
    {
        int layer = LayerMask.NameToLayer(LayerName);
        if (layer < 0)
            return;

        GetComponentsInChildren(true, children);
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i].gameObject.layer != layer)
                children[i].gameObject.layer = layer;
        }
    }
}
