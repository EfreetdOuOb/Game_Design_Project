using System.Collections.Generic;
using UnityEngine;

/// <summary>某個分級從某一層開始的敵人加強倍率。倍率表放在 <see cref="NodeContentDatabase"/> 上調整。</summary>
[System.Serializable]
public class EnemyScalingStep
{
    public BattleTier tier;
    [Tooltip("從第幾層開始（第一層是 0），到同分級的下一格之前都用這格。")]
    [Min(0)] public int fromLayer;
    [Tooltip("血量、護盾、回血量的倍率。")]
    [Min(0f)] public float bodyMultiplier = 1f;
    [Tooltip("攻擊力倍率。")]
    [Min(0f)] public float attackMultiplier = 1f;

    public EnemyScalingStep() { }

    public EnemyScalingStep(BattleTier tier, int fromLayer, float bodyMultiplier, float attackMultiplier)
    {
        this.tier = tier;
        this.fromLayer = fromLayer;
        this.bodyMultiplier = bodyMultiplier;
        this.attackMultiplier = attackMultiplier;
    }
}

/// <summary>生怪時依層數和戰鬥分級加強敵人。只改場上的實例，不改 prefab。</summary>
public static class EnemyScaling
{
    /// <summary>
    /// 同分級裡「起始層不超過目前層」的最後一格；比最低的起始層還低就用最低那格。
    /// 沒有這個分級的格子（或整張表是空的）回傳 null＝不加強。
    /// </summary>
    public static EnemyScalingStep Find(List<EnemyScalingStep> steps, BattleTier tier, int layerIndex)
    {
        // 測試用的戰鬥照普通怪算
        if (tier == BattleTier.Test)
            tier = BattleTier.Normal;

        EnemyScalingStep reached = null;
        EnemyScalingStep lowest = null;
        foreach (EnemyScalingStep step in steps)
        {
            if (step == null || step.tier != tier)
                continue;

            if (step.fromLayer <= layerIndex && (reached == null || step.fromLayer > reached.fromLayer))
                reached = step;
            if (lowest == null || step.fromLayer < lowest.fromLayer)
                lowest = step;
        }

        return reached ?? lowest;
    }

    /// <summary>剛生出來、還沒開打的敵人套用層數倍率和這場戰鬥自己的倍率。強化量和招式倍率不動。</summary>
    public static void Apply(GameObject enemy, EnemyScalingStep step, BattleEncounterDefinition encounter)
    {
        float body = (step != null ? step.bodyMultiplier : 1f) * encounter.bodyMultiplier;
        float attack = (step != null ? step.attackMultiplier : 1f) * encounter.attackMultiplier;

        CombatActor actor = enemy.GetComponent<CombatActor>();
        if (actor != null)
        {
            actor.maxHp = Scale(actor.maxHp, body);
            actor.currentHp = actor.maxHp;
            actor.defensePower = Scale(actor.defensePower, body);
            actor.attackPower = Scale(actor.attackPower, attack);
        }

        EnemyCombatAI ai = enemy.GetComponent<EnemyCombatAI>();
        if (ai != null)
        {
            foreach (EnemyActionStep action in ai.actionSequence)
            {
                if (action != null)
                    action.healAmount = Scale(action.healAmount, body);
            }
        }
    }

    private static int Scale(int value, float multiplier) => Mathf.RoundToInt(value * multiplier);
}
