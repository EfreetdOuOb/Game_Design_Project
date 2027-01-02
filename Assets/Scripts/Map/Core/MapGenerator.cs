using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class MapGenerator
{
    private readonly MapSettings _settings;

    private TutorialRoute _route;

    public MapGenerator(MapSettings settings)
    {
        _settings = settings;
    }

    /// <param name="route">教學的固定路線；null = 正式地圖。走哪些節點會寫回這裡</param>
    public MapGraphData Generate(TutorialRoute route = null)
    {
        _route = route;
        MapGraphData graphData = new MapGraphData
        {
            layers = new List<MapLayerData>()
        };

        for (int layerIndex = 0; layerIndex < _settings.layerCount; layerIndex++)
        {
            MapLayerData layerData = new MapLayerData
            {
                layerIndex = layerIndex,
                nodes = new List<MapNodeData>()
            };

            int nodeCount = GenerateLayerCount(layerIndex);
            for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
                layerData.nodes.Add(new MapNodeData(MapNodeType.None, layerIndex, nodeIndex));

            graphData.layers.Add(layerData);
        }

        // 寶箱、商店的間隔要看「同一條路」，所以先決定連線，再由起點往後逐層決定類型
        GenerateConnections(graphData);
        RemoveCrossConnections(graphData);
        PickRoute(graphData);

        for (int layerIndex = 0; layerIndex < _settings.layerCount; layerIndex++)
            AssignLayerContent(graphData, layerIndex);

        // 菁英附近要有休息區，休息可能在後面的層，所以整張地圖排完才能檢查
        PlaceElites(graphData);

        return graphData;
    }

    private void AssignLayerContent(MapGraphData graphData, int layerIndex)
    {
        List<MapNodeData> nodes = graphData.layers[layerIndex].nodes;
        BattleEncounterDefinition fixedEncounter = GetFixedEncounter(layerIndex);
        LayerMandatoryEventSetting mandatoryEvent = _settings.layerMandatoryEventSettings
            .FirstOrDefault(x => x.layerIndex == layerIndex && !string.IsNullOrWhiteSpace(x.contentId));

        if (fixedEncounter != null)
        {
            foreach (MapNodeData node in nodes)
            {
                node.mapNodeType = fixedEncounter.NodeType;
                node.contentId = fixedEncounter.contentId;
            }
        }
        else if (mandatoryEvent != null)
        {
            foreach (MapNodeData node in nodes)
            {
                node.mapNodeType = MapNodeType.Event;
                node.contentId = mandatoryEvent.contentId;
            }
        }
        else
        {
            MapNodeType[] nodeTypes = GenerateLayerNodeTypes(graphData, layerIndex, nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].mapNodeType = nodeTypes[i];
                nodes[i].contentId = GetDefaultContentId(nodeTypes[i], layerIndex, i);
            }
        }

        if (_route == null || layerIndex >= TutorialRoute.Length)
            return;

        int step = _route.NodeAt(layerIndex);
        MapNodeType forced = _route.ForcedType(layerIndex, step);
        if (forced != MapNodeType.None)
        {
            nodes[step].mapNodeType = forced;
            nodes[step].contentId = TutorialRoute.ForcedContentId(layerIndex);
        }
    }

    // 抽到的菁英不合規則就挪到合規則的普通戰鬥節點；真的沒有位置才少一個
    private void PlaceElites(MapGraphData graphData)
    {
        List<MapNodeData> elites = graphData.layers
            .SelectMany(layer => layer.nodes)
            .Where(node => node.mapNodeType == MapNodeType.Elite && GetFixedEncounter(node.layerIndex) == null)
            .ToList();

        foreach (MapNodeData node in elites)
        {
            // 這一層禁普通戰鬥（第 7 層）就改成寶箱
            LayerNodeRuleSetting rule = _settings.layerNodeRuleSettings
                .FirstOrDefault(x => x.layerIndex == node.layerIndex);
            bool noEnemy = rule != null && rule.bannedNodeTypes.Contains(MapNodeType.Enemy);
            SetType(node, noEnemy ? MapNodeType.Treasure : MapNodeType.Enemy);
        }

        int missing = 0;
        foreach (MapNodeData node in elites)
        {
            if (CanBeElite(graphData, node))
                SetType(node, MapNodeType.Elite);
            else
                missing++;
        }

        List<MapNodeData> candidates = graphData.layers
            .SelectMany(layer => layer.nodes)
            .Where(node => node.mapNodeType == MapNodeType.Enemy
                           && GetFixedEncounter(node.layerIndex) == null && !IsOnRoute(node))
            .ToList();
        Shuffle(candidates);

        foreach (MapNodeData node in candidates)
        {
            if (missing <= 0)
                break;

            if (!CanBeElite(graphData, node))
                continue;

            SetType(node, MapNodeType.Elite);
            missing--;
        }
    }

    private void SetType(MapNodeData node, MapNodeType type)
    {
        node.mapNodeType = type;
        node.contentId = GetDefaultContentId(type, node.layerIndex, node.nodeIndex);
    }

    private bool IsOnRoute(MapNodeData node) =>
        _route != null && node.layerIndex < TutorialRoute.Length && _route.NodeAt(node.layerIndex) == node.nodeIndex;

    private bool CanBeElite(MapGraphData graphData, MapNodeData node)
    {
        int layer = node.layerIndex;
        if (layer < _settings.eliteMinLayer || layer > _settings.eliteMaxLayer)
            return false;

        if (graphData.layers[layer].nodes.Count(x => x.mapNodeType == MapNodeType.Elite) >= _settings.eliteMaxPerLayer)
            return false;

        if (HasAncestorWithin(graphData, layer, node.nodeIndex, MapNodeType.Elite, _settings.eliteMinGap)
            || HasDescendantWithin(graphData, layer, node.nodeIndex, MapNodeType.Elite, _settings.eliteMinGap))
            return false;

        int range = _settings.eliteRestRange;
        return range <= 0
               || EveryPathBeforeRests(graphData, layer, node.nodeIndex, range)
               || EveryPathAfterRests(graphData, layer, node.nodeIndex, range);
    }

    private bool HasDescendantWithin(MapGraphData graphData, int layerIndex, int nodeIndex, MapNodeType type, int distance)
    {
        if (distance <= 0 || layerIndex >= graphData.layers.Count - 1)
            return false;

        return graphData.layers[layerIndex].nodes[nodeIndex].nextLayerConnectedNodes.Any(next =>
            graphData.layers[layerIndex + 1].nodes[next].mapNodeType == type
            || HasDescendantWithin(graphData, layerIndex + 1, next, type, distance - 1));
    }

    // 走到這個節點的每一條路，前 distance 步內都休息過
    private bool EveryPathBeforeRests(MapGraphData graphData, int layerIndex, int nodeIndex, int distance)
    {
        if (distance <= 0 || layerIndex <= 0)
            return false;

        List<MapNodeData> parents = graphData.layers[layerIndex - 1].nodes
            .Where(x => x.nextLayerConnectedNodes.Contains(nodeIndex))
            .ToList();

        return parents.Count > 0 && parents.All(parent => parent.mapNodeType == MapNodeType.Rest
            || EveryPathBeforeRests(graphData, layerIndex - 1, parent.nodeIndex, distance - 1));
    }

    // 從這個節點出發的每一條路，後 distance 步內都會休息
    private bool EveryPathAfterRests(MapGraphData graphData, int layerIndex, int nodeIndex, int distance)
    {
        if (distance <= 0 || layerIndex >= graphData.layers.Count - 1)
            return false;

        List<int> next = graphData.layers[layerIndex].nodes[nodeIndex].nextLayerConnectedNodes;
        return next.Count > 0 && next.All(child =>
            graphData.layers[layerIndex + 1].nodes[child].mapNodeType == MapNodeType.Rest
            || EveryPathAfterRests(graphData, layerIndex + 1, child, distance - 1));
    }

    // 沿著連線挑一條路，相鄰兩個節點一定走得到
    private void PickRoute(MapGraphData graphData)
    {
        if (_route == null)
            return;

        int node = Random.Range(0, graphData.layers[0].nodes.Count);
        for (int layer = 0; layer < TutorialRoute.Length && layer < graphData.layers.Count; layer++)
        {
            _route.SetNodeAt(layer, node);
            List<int> next = graphData.layers[layer].nodes[node].nextLayerConnectedNodes;
            if (next.Count > 0)
                node = next[Random.Range(0, next.Count)];
        }
    }

    /// <summary>這一層隨機挑一場普通戰鬥（跳過教學後，換掉還沒打的教學戰）</summary>
    public string PickNormalBattle(int layerIndex) =>
        PickBattleContentId(BattleTier.Normal, layerIndex, "battle_slime_01");

    private BattleEncounterDefinition GetFixedEncounter(int layerIndex)
    {
        return _settings.layerFixedEncounterSettings
            .FirstOrDefault(x => x.layerIndex == layerIndex && x.encounter != null)?.encounter;
    }

    private int GenerateLayerCount(int layerIndex)
    {
        LayerNodeCountSetting setting = _settings.layerNodeCountSettings
            .FirstOrDefault(x => x.layerIndex == layerIndex);

        if (setting != null && setting.nodeCount > 0)
            return setting.nodeCount;

        if (layerIndex == 0) return Random.Range(3, 5);
        if (layerIndex == _settings.layerCount - 1) return 1;
        return Random.Range(3, 6);
    }

    private MapNodeType[] GenerateLayerNodeTypes(MapGraphData graphData, int layerIndex, int nodeCount)
    {
        MapNodeType[] result = new MapNodeType[nodeCount];
        for (int i = 0; i < result.Length; i++)
            result[i] = MapNodeType.None;

        if (layerIndex == 0)
        {
            for (int i = 0; i < nodeCount; i++)
                result[i] = MapNodeType.Enemy;

            return result;
        }

        if (layerIndex == _settings.layerCount - 1)
        {
            result[0] = MapNodeType.Boss;
            return result;
        }

        // 王關前一層的節點必定是休息點，讓玩家在王關前一定能回血、冥想升級技能
        if (layerIndex == _settings.layerCount - 2 && layerIndex > 0)
        {
            for (int i = 0; i < nodeCount; i++)
                result[i] = MapNodeType.Rest;

            return result;
        }

        // 教學路線上的節點先放好，同一層的上限和之後各層的間隔才會算進它
        if (_route != null && layerIndex < TutorialRoute.Length)
        {
            int step = _route.NodeAt(layerIndex);
            result[step] = _route.ForcedType(layerIndex, step);
        }

        LayerFixedTypeSetting fixedSetting = _settings.layerFixedTypeSettings
            .FirstOrDefault(x => x.layerIndex == layerIndex);

        if (fixedSetting != null)
        {
            for (int i = 0; i < fixedSetting.nodeTypes.Count && i < result.Length; i++)
            {
                if (result[i] == MapNodeType.None)
                    result[i] = fixedSetting.nodeTypes[i];
            }
        }

        LayerNodeRuleSetting ruleSetting = _settings.layerNodeRuleSettings
            .FirstOrDefault(x => x.layerIndex == layerIndex);

        List<int> emptyIndexes = new List<int>();
        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] == MapNodeType.None)
                emptyIndexes.Add(i);
        }

        Shuffle(emptyIndexes);

        if (ruleSetting != null)
        {
            for (int i = 0; i < ruleSetting.requiredNodeTypes.Count && i < emptyIndexes.Count; i++)
            {
                result[emptyIndexes[i]] = ruleSetting.requiredNodeTypes[i];
            }
        }

        // 照打亂過的順序填，有「同一層上限」的類型才不會固定落在前面幾個位置
        foreach (int i in emptyIndexes)
        {
            if (result[i] != MapNodeType.None) continue;

            // 菁英只在指定的層數範圍出現，而且同一層有上限（固定類型或必出規則放的也算）
            bool allowElite = layerIndex >= _settings.eliteMinLayer
                              && layerIndex <= _settings.eliteMaxLayer
                              && result.Count(x => x == MapNodeType.Elite) < _settings.eliteMaxPerLayer;
            bool allowShop = result.Count(x => x == MapNodeType.Shop) < _settings.shopMaxPerLayer
                             && !HasAncestorWithin(graphData, layerIndex, i, MapNodeType.Shop, _settings.shopMinGap);
            bool allowTreasure = !HasAncestorWithin(graphData, layerIndex, i, MapNodeType.Treasure, _settings.treasureMinGap);
            result[i] = GetRandomType(layerIndex, ruleSetting, allowElite, allowShop, allowTreasure);
        }

        return result;
    }

    // 往回走 distance 層以內，有沒有任何一條路經過這種節點
    private bool HasAncestorWithin(MapGraphData graphData, int layerIndex, int nodeIndex, MapNodeType type, int distance)
    {
        if (distance <= 0 || layerIndex <= 0)
            return false;

        foreach (MapNodeData parent in graphData.layers[layerIndex - 1].nodes)
        {
            if (!parent.nextLayerConnectedNodes.Contains(nodeIndex))
                continue;

            if (parent.mapNodeType == type
                || HasAncestorWithin(graphData, layerIndex - 1, parent.nodeIndex, type, distance - 1))
                return true;
        }

        return false;
    }

    private MapNodeType GetRandomType(int layerIndex, LayerNodeRuleSetting ruleSetting,
        bool allowElite, bool allowShop, bool allowTreasure)
    {
        List<MapNodeType> pool = new List<MapNodeType>
        {
            MapNodeType.Enemy,
            MapNodeType.Shop,
            MapNodeType.Treasure,
            MapNodeType.Rest,
            MapNodeType.Event
        };

        if (allowElite)
            pool.Add(MapNodeType.Elite);
        if (!allowShop)
            pool.Remove(MapNodeType.Shop);
        if (!allowTreasure)
            pool.Remove(MapNodeType.Treasure);

        if (ruleSetting != null && ruleSetting.bannedNodeTypes != null)
            pool = pool.Where(x => !ruleSetting.bannedNodeTypes.Contains(x)).ToList();

        if (pool.Count == 0)
            return MapNodeType.Enemy;

        if (ruleSetting != null && ruleSetting.useRuleOnly)
            return pool[Random.Range(0, pool.Count)];

        Dictionary<MapNodeType, float> weights = GetWeights(layerIndex);

        // 這次不能出的類型，權重全部加到普通戰鬥
        float enemyBonus = weights.Where(x => !pool.Contains(x.Key)).Sum(x => x.Value);
        float total = pool.Sum(x => weights[x]) + (pool.Contains(MapNodeType.Enemy) ? enemyBonus : 0f);
        float roll = Random.value * total;

        foreach (MapNodeType type in pool)
        {
            roll -= weights[type] + (type == MapNodeType.Enemy ? enemyBonus : 0f);
            if (roll < 0f)
                return type;
        }

        return pool[pool.Count - 1];
    }

    private Dictionary<MapNodeType, float> GetWeights(int layerIndex)
    {
        float treasureWeight = _settings.treasureWeight;
        float redistributed = 0f;

        LayerTreasureWeightSetting treasureSetting = _settings.layerTreasureWeightSettings
            .FirstOrDefault(x => layerIndex >= x.minLayer && layerIndex <= x.maxLayer);
        if (treasureSetting != null)
        {
            redistributed = treasureWeight - treasureSetting.treasureWeight;
            treasureWeight = treasureSetting.treasureWeight;
        }

        return new Dictionary<MapNodeType, float>
        {
            { MapNodeType.Enemy, _settings.enemyWeight + redistributed * 0.5f },
            { MapNodeType.Elite, _settings.eliteWeight },
            { MapNodeType.Shop, _settings.shopWeight },
            { MapNodeType.Treasure, treasureWeight },
            { MapNodeType.Rest, _settings.restWeight },
            { MapNodeType.Event, _settings.eventWeight + redistributed * 0.5f }
        };
    }

    private string GetDefaultContentId(MapNodeType nodeType, int layerIndex, int nodeIndex)
    {
        switch (nodeType)
        {
            case MapNodeType.Enemy:
                return PickBattleContentId(BattleTier.Normal, layerIndex, "battle_slime_01");

            case MapNodeType.Elite:
                return PickBattleContentId(BattleTier.Elite, layerIndex, "battle_slime_01");

            case MapNodeType.Boss:
                return PickBattleContentId(BattleTier.Boss, layerIndex, "battle_boss_01");

            case MapNodeType.Event:
                return "event_default_01";

            case MapNodeType.Shop:
                return "shop_default_01";

            case MapNodeType.Rest:
                return "rest_default_01";

            case MapNodeType.Treasure:
                return "treasure_default_01";

            default:
                return string.Empty;
        }
    }

    // 從戰鬥目錄裡挑一場：分級相同、而且這一層在它的出現範圍內。挑不到就退回 fallbackId，避免地圖出現空節點
    private string PickBattleContentId(BattleTier tier, int layerIndex, string fallbackId)
    {
        NodeContentDatabase database = _settings.nodeContentDatabase;
        if (database == null)
        {
            Debug.LogWarning("MapSettings 沒有指定 nodeContentDatabase，戰鬥節點改用預設戰鬥");
            return fallbackId;
        }

        List<BattleEncounterDefinition> candidates = database.battleEncounters
            .Where(x => x != null && !string.IsNullOrWhiteSpace(x.contentId) && x.tier == tier && x.IsAvailableAt(layerIndex))
            .ToList();

        if (candidates.Count == 0)
        {
            Debug.LogWarning($"第 {layerIndex} 層找不到「{tier}」分級的戰鬥設定，改用 {fallbackId}");
            return fallbackId;
        }

        // 先決定單怪或多怪再挑，新增戰鬥設定檔才不會改變多怪的占比
        bool mixed = candidates.Any(x => x.IsGroup) && candidates.Any(x => !x.IsGroup);
        if (mixed)
        {
            bool group = Random.value < _settings.groupBattleChance;
            candidates.RemoveAll(x => x.IsGroup != group);
        }

        return candidates[Random.Range(0, candidates.Count)].contentId;
    }

    private void GenerateConnections(MapGraphData graphData)
    {
        for (int i = 0; i < graphData.layers.Count - 1; i++)
        {
            List<MapNodeData> currentLayer = graphData.layers[i].nodes;
            List<MapNodeData> nextLayer = graphData.layers[i + 1].nodes;

            int currentCount = currentLayer.Count;
            int nextCount = nextLayer.Count;

            if (currentCount <= nextCount)
            {
                List<int> nextIndexes = nextLayer.Select(n => n.nodeIndex).ToList();
                List<List<int>> splitList = RandomSplit(nextIndexes, currentCount);

                for (int j = 0; j < currentLayer.Count; j++)
                {
                    currentLayer[j].nextLayerConnectedNodes.AddRange(splitList[j]);
                }
            }
            else
            {
                List<int> currentIndexes = currentLayer.Select(n => n.nodeIndex).ToList();
                List<List<int>> splitList = RandomSplit(currentIndexes, nextCount);

                Dictionary<int, List<int>> valueToIndexes = new Dictionary<int, List<int>>();
                for (int k = 0; k < splitList.Count; k++)
                {
                    foreach (int num in splitList[k])
                    {
                        if (!valueToIndexes.ContainsKey(num))
                            valueToIndexes[num] = new List<int>();

                        valueToIndexes[num].Add(k);
                    }
                }

                List<List<int>> result = valueToIndexes.Values.ToList();

                for (int j = 0; j < currentLayer.Count; j++)
                {
                    currentLayer[j].nextLayerConnectedNodes.AddRange(result[j]);
                }
            }
        }
    }

    private void RemoveCrossConnections(MapGraphData graphData)
    {
        for (int i = 0; i < graphData.layers.Count - 1; i++)
        {
            List<MapNodeData> currentLayer = graphData.layers[i].nodes;
            List<MapNodeData> nextLayer = graphData.layers[i + 1].nodes;

            for (int j = 0; j < currentLayer.Count; j++)
            {
                MapNodeData mapNode = currentLayer[j];
                mapNode.nextLayerConnectedNodes = mapNode.nextLayerConnectedNodes.Distinct().ToList();
                mapNode.nextLayerConnectedNodes.Sort();

                if (j == 0) continue;

                MapNodeData previousMapNode = currentLayer[j - 1];

                if (mapNode.nextLayerConnectedNodes.Count > 1 && currentLayer.Count <= nextLayer.Count)
                {
                    int currentMinIndex = mapNode.nextLayerConnectedNodes.Min();
                    int previousMaxIndex = previousMapNode.nextLayerConnectedNodes.Max();

                    if (currentMinIndex < previousMaxIndex)
                        mapNode.nextLayerConnectedNodes.Remove(currentMinIndex);
                }
            }
        }
    }

    private List<List<int>> RandomSplit(List<int> list, int groupCount)
    {
        List<List<int>> result = new List<List<int>>();

        if (list == null || list.Count == 0 || groupCount <= 0)
            return result;

        if (list.Count < groupCount)
            groupCount = list.Count;

        List<int> elementCounts = new List<int>();
        for (int i = 0; i < groupCount; i++)
            elementCounts.Add(1);

        int remainingElements = list.Count - groupCount;

        int specialGroupsCount = Mathf.Min(Random.Range(1, 4), groupCount);
        List<int> specialGroups = new List<int>();
        for (int i = 0; i < groupCount; i++)
            specialGroups.Add(i);

        Shuffle(specialGroups);
        specialGroups = specialGroups.Take(specialGroupsCount).ToList();

        while (remainingElements > 0)
        {
            if (Random.value < 0.75f && specialGroups.Count > 0)
            {
                int randomSpecialGroup = specialGroups[Random.Range(0, specialGroups.Count)];
                elementCounts[randomSpecialGroup]++;
            }
            else
            {
                int randomGroup = Random.Range(0, groupCount);
                elementCounts[randomGroup]++;
            }

            remainingElements--;
        }

        int index = 0;
        for (int i = 0; i < groupCount; i++)
        {
            result.Add(list.GetRange(index, elementCounts[i]));
            index += elementCounts[i];
        }

        return AddRandomElementToNestedList(result);
    }

    private List<List<int>> AddRandomElementToNestedList(List<List<int>> nestedList)
    {
        if (nestedList == null || nestedList.Count <= 1)
            return nestedList;

        for (int i = 0; i < nestedList.Count; i++)
        {
            if (Random.value < 0.7f)
                continue;

            if (nestedList[i] == null)
                nestedList[i] = new List<int>();

            if (nestedList[i].Count >= 3)
                continue;

            List<int> candidateSources = new List<int>();

            if (i - 1 >= 0 && nestedList[i - 1] != null && nestedList[i - 1].Count > 0)
                candidateSources.Add(i - 1);

            if (i + 1 < nestedList.Count && nestedList[i + 1] != null && nestedList[i + 1].Count > 0)
                candidateSources.Add(i + 1);

            if (candidateSources.Count == 0)
                continue;

            int sourceIndex = candidateSources[Random.Range(0, candidateSources.Count)];
            int valueToAdd;

            if (sourceIndex < i)
                valueToAdd = nestedList[sourceIndex].Max();
            else
                valueToAdd = nestedList[sourceIndex].Min();

            if (!nestedList[i].Contains(valueToAdd))
                nestedList[i].Add(valueToAdd);
        }

        return nestedList;
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}

public class MapGraphData
{
    public List<MapLayerData> layers = new();
}

public class MapLayerData
{
    public int layerIndex;
    public List<MapNodeData> nodes = new();
}

public class MapNodeData
{
    public MapNodeType mapNodeType;
    public int layerIndex;
    public int nodeIndex;
    public List<int> nextLayerConnectedNodes = new();
    public string contentId;

    public MapNodeData(MapNodeType mapNodeType, int layerIndex, int nodeIndex, string contentId = "")
    {
        this.mapNodeType = mapNodeType;
        this.layerIndex = layerIndex;
        this.nodeIndex = nodeIndex;
        this.contentId = contentId;
    }
}