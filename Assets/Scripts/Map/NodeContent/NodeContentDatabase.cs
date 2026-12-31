using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NodeContentDatabase", menuName = "Game/Node Content/Database")]
public class NodeContentDatabase : ScriptableObject
{
    public List<BattleEncounterDefinition> battleEncounters = new();
    public List<NodeRewardDefinition> nodeRewards = new();
    public List<EventDefinition> eventDefinitions = new();
    [Tooltip("自動維護，不用手動編輯。菁英戰的遺物獎勵從這裡抽。")]
    public List<RelicDefinition> relics = new();

    [Header("層數加強")]
    [Tooltip("敵人依戰鬥分級和層數加強（不改 prefab）。層數從 0 算，玩家看到的第 1 層填 0。")]
    public List<EnemyScalingStep> enemyScaling = new()
    {
        new EnemyScalingStep(BattleTier.Normal, 0, 1f, 1f),
        new EnemyScalingStep(BattleTier.Normal, 2, 1.15f, 1.1f),
        new EnemyScalingStep(BattleTier.Normal, 8, 1.4f, 1.25f),
        new EnemyScalingStep(BattleTier.Elite, 5, 0.8f, 0.88f),
        new EnemyScalingStep(BattleTier.Elite, 8, 1f, 1f),
        new EnemyScalingStep(BattleTier.Boss, 14, 1f, 1f)
    };

    /// <summary>從還沒擁有的遺物裡隨機抽一個；全部都有了就回傳 null</summary>
    public RelicDefinition GetRandomUnownedRelic()
    {
        List<RelicDefinition> unowned = relics.FindAll(x =>
            x != null && !string.IsNullOrEmpty(x.relicId)
            && !(RelicManager.Instance != null && RelicManager.Instance.HasRelic(x.relicId)));

        return unowned.Count == 0 ? null : unowned[Random.Range(0, unowned.Count)];
    }

    public BattleEncounterDefinition GetBattleEncounter(string contentId)
    {
        return battleEncounters.Find(x => x != null && x.contentId == contentId);
    }

    public NodeRewardDefinition GetNodeReward(string contentId)
    {
        return nodeRewards.Find(x => x != null && x.contentId == contentId);
    }

    // 每次進事件節點時呼叫，從所有已設定的事件裡隨機抽一個
    public EventDefinition GetRandomEventDefinition()
    {
        if (eventDefinitions == null || eventDefinitions.Count == 0)
            return null;

        List<EventDefinition> validEvents = eventDefinitions.FindAll(x => x != null);
        if (validEvents.Count == 0)
            return null;

        return validEvents[Random.Range(0, validEvents.Count)];
    }
}