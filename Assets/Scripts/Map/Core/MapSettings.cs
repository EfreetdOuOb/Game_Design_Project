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
    [Range(0f, 1f)] public float enemyWeight = 0.35f;
    [Tooltip("菁英節點的權重。只在下面「菁英出現的層數」裡才會抽到，其他層這份權重會算回普通戰鬥（所以那些層普通戰鬥是 enemyWeight＋這個值）。")]
    [Range(0f, 1f)] public float eliteWeight = 0.10f;
    [Range(0f, 1f)] public float shopWeight = 0.20f;
    [Range(0f, 1f)] public float treasureWeight = 0.15f;
    [Range(0f, 1f)] public float restWeight = 0.10f;
    [Range(0f, 1f)] public float eventWeight = 0.10f;

    [Header("寶箱")]
    [Tooltip("這些層的寶箱權重改用這裡的值，少掉的部分平分給普通戰鬥和事件。層數從 0 算。")]
    public List<LayerTreasureWeightSetting> layerTreasureWeightSettings = new();
    [Tooltip("同一條路上，兩個寶箱之間至少隔幾個別的節點（1＝不能連續）")]
    [Min(0)] public int treasureMinGap = 1;

    [Header("商店")]
    [Tooltip("同一條路上，兩個商店之間至少隔幾個別的節點")]
    [Min(0)] public int shopMinGap = 2;
    [Tooltip("同一層最多幾個商店")]
    [Min(0)] public int shopMaxPerLayer = 1;

    [Header("必經事件")]
    [Tooltip("這一層的每個節點都是同一個事件，不會抽成隨機事件。層數從 0 算。")]
    public List<LayerMandatoryEventSetting> layerMandatoryEventSettings = new();

    [Header("菁英出現的層數")]
    [Tooltip("菁英節點最早出現的層（第一層是 0）")]
    [Min(0)] public int eliteMinLayer = 5;
    [Tooltip("菁英節點最晚出現的層（含）")]
    [Min(0)] public int eliteMaxLayer = 12;
    [Tooltip("同一層最多幾個菁英節點")]
    [Min(0)] public int eliteMaxPerLayer = 1;
    [Tooltip("同一條路上，兩個菁英之間至少隔幾個別的節點（1＝不能連續）")]
    [Min(0)] public int eliteMinGap = 1;
    [Tooltip("經過菁英的每一條路，往前或往後這麼多步之內一定有休息區。0＝不限制")]
    [Min(0)] public int eliteRestRange = 2;

    [Header("戰鬥怪物來源")]
    [Tooltip("戰鬥節點會從這個目錄裡的所有 BattleEncounterDefinition 依「分級、最早／最晚出現層」自動挑選。新增戰鬥設定檔只要建資產就會自動登記並出現，不用改這裡。")]
    public NodeContentDatabase nodeContentDatabase;
    [Tooltip("普通戰鬥節點在單怪、多怪都有得挑的層，抽到多怪的機率。第 1～4 層只有單怪，所以整張地圖的占比會比這個值低。")]
    [Range(0f, 1f)] public float groupBattleChance = 0.5f;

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
public class LayerTreasureWeightSetting
{
    public int minLayer;
    [Tooltip("含這一層")]
    public int maxLayer;
    [Range(0f, 1f)] public float treasureWeight;
}

[System.Serializable]
public class LayerMandatoryEventSetting
{
    public int layerIndex;
    public string contentId;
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