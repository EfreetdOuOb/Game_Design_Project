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

    // ---- 流派動作。實際結算和預覽都走這裡 ----

    /// <summary>這個點在第 order 個連到時，總共多加幾倍（光點、破綻、轉換用加的）</summary>
    public static float PointBonus(GestureResult gesture, GesturePointSnapshot snap, int order, LightPoint light)
    {
        float bonus = snap.extraBonus;
        if (HitsLight(gesture, snap, order, light))
            bonus += LightPoint.Bonus;
        return bonus;
    }

    /// <summary>
    /// 這個點在第 order 個連到時有沒有踩中光點。層數、虛弱回合、技能削韌只看這個（不吃破綻、轉換的加成）。
    /// </summary>
    public static bool HitsLight(GestureResult gesture, GesturePointSnapshot snap, int order, LightPoint light)
    {
        if (light == null)
            return false;

        int at = light.PointIdAt(gesture, order);
        if (snap.pointId != at)
            return false;

        // 移光的回合，過中心後光點在對面：不用管順序
        return at != light.PointId || LightOrdinal(gesture, order, light) == order;
    }

    /// <summary>第 order 個點要拿來比對的光點順位（破韌可能多算一個）</summary>
    public static int LightOrdinal(GestureResult gesture, int order, LightPoint light)
    {
        if (light == null)
            return 0;

        return gesture != null && gesture.extraOrdinal > 0 && order == gesture.extraOrdinal ? order : light.Ordinal;
    }

    /// <summary>破韌：這個點是不是照順位連到光點（要多削 1 點韌性）</summary>
    public static bool HitsLightOrdinal(GestureResult gesture, GesturePointSnapshot snap, int order, LightPoint light)
    {
        return gesture != null && gesture.breakOpen && !snap.closing
            && snap.finalFunction != PointFunction.Transform
            && HitsLight(gesture, snap, order, light)
            && LightOrdinal(gesture, order, light) == order; // 破韌仍然看數字
    }

    public static void ReduceOnePoise(CombatActor target)
    {
        if (!CombatTargetQuery.IsAlive(target))
            return;

        EnemyPoise poise = CombatTargetQuery.FindPoise(target);
        if (poise != null)
            poise.ReducePoise(1);
    }

    // ---- 反制 ----

    /// <summary>一筆連滿時要扣韌性的敵人：封點的、立牆的</summary>
    public static void CollectCounterSources(List<CombatActor> sources)
    {
        sources.Clear();
        if (BoardInterference.SealSource != null)
            sources.Add(BoardInterference.SealSource);
        if (BoardInterference.WallSource != null)
            sources.Add(BoardInterference.WallSource);
    }

    /// <summary>蝕毒：造成等於目前毒層數的傷害，毒不消耗。回傳有沒有打出去。</summary>
    public static bool VenomReplay(CombatActor self, CombatActor target)
    {
        if (!CombatTargetQuery.IsAlive(target) || target.PoisonStacks <= 0)
            return false;

        DamageCalculator.Deal(new DamageRequest(self, target, target.PoisonStacks));
        return true;
    }

    /// <summary>鐵壁：連回起點給護盾，回傳實際增加的量</summary>
    public static int LoopShield(CombatActor self, GestureResult gesture)
    {
        return CombatActionResolver.GrantShield(self, DistinctPoints(gesture) * StyleActions.LoopShieldPerPoint);
    }

    public static int DistinctPoints(GestureResult gesture)
    {
        HashSet<int> ids = new HashSet<int>();
        for (int i = 0; i < gesture.pointSnapshots.Count; i++)
            ids.Add(gesture.pointSnapshots[i].pointId);
        return ids.Count;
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
            // 教學戰一、二的敵人故意沒有韌性
            Debug.Log($"[韌性判定] {target.actorId} 沒有韌性");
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
