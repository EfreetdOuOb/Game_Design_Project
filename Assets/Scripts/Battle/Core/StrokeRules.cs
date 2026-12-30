using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一筆手勢裡「每個點做什麼」的共用規則。實際結算（<see cref="GestureCombatActionHandler"/>）和
/// 畫線時的預覽（<see cref="StrokeForecast"/>）都走這裡，改規則只要改一個地方。
/// </summary>
public static class StrokeRules
{
    /// <summary>一個攻擊點 = 出手一次；回傳實際扣掉的血量</summary>
    public static int Attack(CombatActor self, CombatActor target, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            if (target == null || target.currentHp <= 0)
                break;

            total += CombatActionResolver.Strike(self, target).HpLoss;
        }

        return total;
    }

    /// <summary>上毒。層數吃光點 2 倍（只吃單點倍率，不吃蓄勢）。</summary>
    public static void ApplyPoison(CombatActor target, int stacks, StrokeContext stroke)
    {
        if (stacks <= 0 || !CombatTargetQuery.IsAlive(target))
            return;

        float point = stroke != null ? stroke.PointBonus : 0f;
        target.ApplyDebuff(CombatActor.PoisonDebuffId, Mathf.RoundToInt(stacks * (1f + point)), 0);
    }

    /// <summary>攻擊點、防禦點結算完後，套用前一個技能留給它的「下一個」加成。</summary>
    public static void ResolveNextBonus(CombatActor self, CombatActor target, StrokeContext stroke, PointFunction function)
    {
        if (stroke == null)
            return;

        NextPointBonus bonus = stroke.Incoming;
        if (function == PointFunction.Attack)
        {
            Attack(self, target, bonus.extraHits);
            ApplyPoison(target, bonus.poison, stroke);
        }
        else if (function == PointFunction.Defense)
        {
            if (bonus.extraDamage > 0 && CombatTargetQuery.IsAlive(target))
                DamageCalculator.Deal(new DamageRequest(self, target, bonus.extraDamage));
            CombatActionResolver.GrantShield(self, bonus.extraShield);
        }
    }

    /// <summary>累積攻擊點，每滿 perPoise 個削 1 點韌性。目標已經倒下時這幾個攻擊點不計。</summary>
    public static void AccumulatePoise(CombatActor target, int attackCount, int perPoise, ref int pending)
    {
        if (attackCount <= 0)
            return;

        if (target == null || target.currentHp <= 0)
        {
            Debug.Log("[韌性判定] 沒有活著的目標，不累積攻擊點");
            return;
        }

        EnemyPoise poise = CombatTargetQuery.FindPoise(target);
        if (poise == null)
        {
            Debug.LogWarning($"[韌性判定] 在 {target.actorId} 身上找不到 EnemyPoise");
            return;
        }

        perPoise = Mathf.Max(1, perPoise);
        pending += attackCount;
        int poiseDamage = pending / perPoise;
        Debug.Log($"[韌性判定] 本回合累積攻擊點 = {pending}，削韌 {poiseDamage}");
        if (poiseDamage <= 0)
            return;

        pending %= perPoise;
        poise.ReducePoise(poiseDamage);
        CombatUI.Instance?.AppendBattleLog($"{target.actorId} 因連續攻擊，韌性 -{poiseDamage}");
    }

    public static SkillExecutionContext SkillContext(
        string skillId, CombatActor self, CombatActor target, GestureResult result,
        SkillExecutionReport report, IReadOnlyList<CombatActor> aliveEnemies, StrokeContext stroke)
    {
        return new SkillExecutionContext
        {
            self = self,
            target = target,
            gestureResult = result,
            report = report,
            skillUpgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(skillId),
            allEnemies = aliveEnemies,
            stroke = stroke
        };
    }

    /// <summary>多段動畫的傷害技能：傷害跟著動畫分段打，段數由「結束時造成傷害」的動畫數決定</summary>
    public static bool UsesStagedDamage(SkillDefinition skill)
    {
        if (!(skill is DamageSkillDefinition) || !skill.useMultipleAnimationStages
            || skill.animationStages == null || skill.animationStages.Count < 2)
            return false;

        for (int i = 0; i < skill.animationStages.Count; i++)
        {
            if (skill.animationStages[i] == null || string.IsNullOrEmpty(skill.animationStages[i].animationStateName))
                return false;
        }

        return true;
    }
}
