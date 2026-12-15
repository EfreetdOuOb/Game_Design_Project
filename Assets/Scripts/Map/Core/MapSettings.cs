using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MapSettings", menuName = "Game/Map Settings")]
public class MapSettings : ScriptableObject
{
    [Header("Map Layout")]
    [Tooltip("Horizontal：地圖由左往右推進（起點在最左）。Vertical：由下往上推進（起點在最下）。")]
    public MapOrientation orientation = MapOrientation.Horizontal;
    public int layerCount = 16;
    [Tooltip("同一層裡，相鄰節點的間距（Vertical 時是左右間距，Horizontal 時是上下間距）")]
    public int mapNodeWidth = 100;
    [Tooltip("層與層之間的間距（Vertical 時是上下間距，Horizontal 時是左右間距）")]
    public int mapNodeHeight = 100;
    [Tooltip("地圖起點與終點兩端留的空白")]
    public int padding = 50;

    [Header("Default Spawn Weight")]
    [Range(0f, 1f)] public float enemyWeight = 0.45f;
    [Range(0f, 1f)] public float shopWeight = 0.20f;
    [Range(0f, 1f)] public float treasureWeight = 0.15f;
    [Range(0f, 1f)] public float restWeight = 0.10f;
    [Range(0f, 1f)] public float eventWeight = 0.10f;

    [Header("Enemy Encounter Pool")]
    [Tooltip("普通敵人節點會從這些 BattleEncounterDefinition 的 contentId 中隨機選擇。留空時使用 battle_slime_01。")]
    public List<string> enemyContentIds = new() { "battle_slime_01" };

    [Header("Layer Count Settings")]
    public List<LayerNodeCountSetting> layerNodeCountSettings = new();

    [Header("Fixed Node Type Settings")]
    public List<LayerFixedTypeSetting> layerFixedTypeSettings = new();

    [Header("指定某一層的戰鬥")]
    [Tooltip("把某一層固定成某一場戰鬥（教學關用）：那一層的所有節點都會變成它，優先於其他設定。第一層是 0。")]
    public List<LayerFixedEncounterSetting> layerFixedEncounterSettings = new();

    [Header("Layer Rule Settings")]
    public List<LayerNodeRuleSetting> layerNodeRuleSettings = new();

    [Header("Node Icon Settings")]
    public List<MapNodeSpriteSetting> mapNodeSpriteSettings = new();
    public Sprite defaultNodeSprite;

    private void OnValidate()
    {
        layerCount = Mathf.Max(2, layerCount);
        mapNodeWidth = Mathf.Max(1, mapNodeWidth);
        mapNodeHeight = Mathf.Max(1, mapNodeHeight);
        padding = Mathf.Max(0, padding);

        if (layerNodeCountSettings != null)
        {
            foreach (var setting in layerNodeCountSettings)
            {
                setting.layerIndex = Mathf.Clamp(setting.layerIndex, 0, layerCount - 1);
                setting.nodeCount = Mathf.Max(1, setting.nodeCount);
            }
        }

        if (layerFixedTypeSettings != null)
        {
            foreach (var setting in layerFixedTypeSettings)
            {
                setting.layerIndex = Mathf.Clamp(setting.layerIndex, 0, layerCount - 1);
            }
        }

        if (layerFixedEncounterSettings != null)
        {
            foreach (var setting in layerFixedEncounterSettings)
            {
                setting.layerIndex = Mathf.Clamp(setting.layerIndex, 0, layerCount - 1);
            }
        }

        if (layerNodeRuleSettings != null)
        {
            foreach (var setting in layerNodeRuleSettings)
            {
                setting.layerIndex = Mathf.Clamp(setting.layerIndex, 0, layerCount - 1);
            }
        }
    }
}

public enum MapOrientation
{
    Vertical,
    Horizontal
}

[System.Serializable]
public class LayerNodeCountSetting
{
    public int layerIndex;
    public int nodeCount;
}

[System.Serializable]
public class LayerFixedTypeSetting
{
    public int layerIndex;
    public List<MapNodeType> nodeTypes = new();
}

[System.Serializable]
public class LayerFixedEncounterSetting
{
    public int layerIndex;
    public BattleEncounterDefinition encounter;
}

[System.Serializable]
public class LayerNodeRuleSetting
{
    public int layerIndex;
    public bool useRuleOnly = false;
    public List<MapNodeType> requiredNodeTypes = new();
    public List<MapNodeType> bannedNodeTypes = new();
}

[System.Serializable]
public class MapNodeSpriteSetting
{
    public MapNodeType nodeType;
    public Sprite icon;
}