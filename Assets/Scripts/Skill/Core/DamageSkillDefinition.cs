using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skills/Damage Skill", fileName = "SK_Damage")]
public class DamageSkillDefinition : SkillDefinition
{
    public override bool HitsEnemy => true;

    public sealed class AnimationExecution
    {
        internal SkillExecutionContext context;
        internal int baseHitCount;
        internal int upgradedBonusHitCount;
        internal int hitsApplied;
        internal int baseHitsApplied;
        internal int damagePerHit;
        internal float damageMultiplier;
        internal int totalDamage;
    }

    public int damage = 20;
    public bool scaleWithCasterAttackPower = false;

    [Header("進階")]
    [Tooltip("攻擊次數（雙擊設 2）")]
    public int hitCount = 1;
    [Tooltip("是否對場上所有敵人生效（範圍技能）")]
    public bool hitsAllEnemies = false;
    [Tooltip("多段攻擊途中目標死亡時，剩下的攻擊轉向下一個敵人（三連刺）")]
    public bool overflowToNextEnemy = false;
    [Tooltip("造成傷害後額外執行的效果（虛弱、麻痺、削韌…）")]
    public List<SkillEffectDefinition> extraEffects = new List<SkillEffectDefinition>();

    [Header("條件加成")]
    [Tooltip("目標處於暈眩或有任何 debuff（易傷、虛弱…）時，傷害乘上這個倍率（背刺用）。1 = 沒有加成。")]
    public float afflictedTargetMultiplier = 1f;
    [Tooltip("依戰況增加傷害的零件（目標狀態層數、這一筆打中幾下、是否過轉換點…）")]
    public List<DamageBonusDefinition> damageBonuses = new List<DamageBonusDefinition>();

    [Header("升級")]
    [Tooltip("升級後每次攻擊額外增加的傷害")]
    public int upgradedBonusDamage = 0;
    [Tooltip("升級後額外增加的攻擊次數")]
    public int upgradedBonusHits = 0;

    public override void Execute(SkillExecutionContext context)
    {
        if (context == null)
            return;

        CombatActor originalTarget = context.target;

        if (hitsAllEnemies && context.allEnemies != null && context.allEnemies.Count > 0)
        {
            // 複製一份避免迭代時清單被改動
            List<CombatActor> enemies = new List<CombatActor>(context.allEnemies);
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null || enemies[i].currentHp <= 0)
                    continue;

                context.target = enemies[i];
                ExecuteOnCurrentTarget(context);
            }
        }
        else
        {
            ExecuteOnCurrentTarget(context);
        }

        context.target = originalTarget;
    }

    public AnimationExecution BeginAnimationExecution(SkillExecutionContext context)
    {
        if (context == null)
            return null;

        CombatActor target = context.target;
        int damagePerHit = damage + (context.skillUpgraded ? upgradedBonusDamage : 0);
        if (scaleWithCasterAttackPower && context.self != null)
            damagePerHit += context.self.EffectiveAttackPower;

        for (int i = 0; i < damageBonuses.Count; i++)
        {
            if (damageBonuses[i] != null)
                damagePerHit += damageBonuses[i].Evaluate(context);
        }

        return new AnimationExecution
        {
            context = context,
            baseHitCount = Mathf.Max(1, hitCount),
            upgradedBonusHitCount = context.skillUpgraded ? upgradedBonusHits : 0,
            damagePerHit = damagePerHit,
            damageMultiplier = target != null && CombatTargetQuery.CountAfflictionStacks(target) > 0
                ? afflictedTargetMultiplier
                : 1f
        };
    }

    public bool ExecuteAnimationDamageHit(AnimationExecution execution)
    {
        if (execution == null || execution.baseHitsApplied >= execution.baseHitCount)
            return false;

        if (!ApplyAnimationDamageHit(execution))
            return false;

        execution.baseHitsApplied++;
        return true;
    }

    private bool ApplyAnimationDamageHit(AnimationExecution execution)
    {
        SkillExecutionContext context = execution.context;
        CombatActor target = context.target;
        if (!CombatTargetQuery.IsAlive(target) && overflowToNextEnemy)
        {
            target = FindNextAlive(context.allEnemies);
            context.target = target;
        }

        if (!CombatTargetQuery.IsAlive(target))
            return false;

        int hpLoss = DamageCalculator.Deal(
            new DamageRequest(context.self, target, execution.damagePerHit, execution.damageMultiplier)).HpLoss;
        execution.totalDamage += hpLoss;
        execution.hitsApplied++;
        if (context.report != null)
            context.report.totalDamageDealt += hpLoss;

        return true;
    }

    public void CompleteAnimationExecution(AnimationExecution execution)
    {
        if (execution == null)
            return;

        for (int i = 0; i < execution.upgradedBonusHitCount; i++)
        {
            if (!ApplyAnimationDamageHit(execution))
                break;
        }

        SkillExecutionContext context = execution.context;
        for (int i = 0; i < extraEffects.Count; i++)
            extraEffects[i]?.Apply(context);

        if (execution.totalDamage > 0 || damage > 0)
        {
            string targetName = context.target != null ? context.target.actorId : "無目標";
            Debug.Log($"[技能] {displayName}（{skillId}）對 {targetName} 造成 {execution.totalDamage}（{execution.hitsApplied} 次 x {execution.damagePerHit}）。");
            if (context.self != null)
                CombatUI.Instance?.AppendBattleLog($"{context.self.actorId} 使用 {displayName}，對 {targetName} 造成 {execution.totalDamage} 傷害");
        }
    }

    private static CombatActor FindNextAlive(IReadOnlyList<CombatActor> enemies)
    {
        for (int i = 0; enemies != null && i < enemies.Count; i++)
        {
            if (CombatTargetQuery.IsAlive(enemies[i]))
                return enemies[i];
        }

        return null;
    }

    private void ExecuteOnCurrentTarget(SkillExecutionContext context)
    {
        CombatActor self = context.self;
        CombatActor target = context.target;
        if (target == null)
            return;

        int perHit = damage + (context.skillUpgraded ? upgradedBonusDamage : 0);
        if (scaleWithCasterAttackPower && self != null)
            perHit += self.EffectiveAttackPower;

        // 加成在出手前算一次，多段攻擊的每一下用同一個數字，玩家才算得出來
        for (int i = 0; i < damageBonuses.Count; i++)
        {
            if (damageBonuses[i] != null)
                perHit += damageBonuses[i].Evaluate(context);
        }

        int hits = Mathf.Max(1, hitCount + (context.skillUpgraded ? upgradedBonusHits : 0));

        // 暈眩（麻痺、韌性歸零）或身上有任何負面狀態
        float multiplier = CombatTargetQuery.CountAfflictionStacks(target) > 0 ? afflictedTargetMultiplier : 1f;

        int totalActual = 0;
        for (int i = 0; i < hits; i++)
        {
            if (!CombatTargetQuery.IsAlive(target))
            {
                CombatActor next = overflowToNextEnemy ? FindNextAlive(context.allEnemies) : null;
                if (next == null)
                    break;

                target = next;
                context.target = next;
            }

            totalActual += DamageCalculator.Deal(new DamageRequest(self, target, perHit, multiplier)).HpLoss;
        }

        if (context.report != null)
            context.report.totalDamageDealt += totalActual;

        if (totalActual > 0 || damage > 0)
        {
            Debug.Log($"[技能] {displayName}（{skillId}）對 {target.actorId} 造成 {totalActual}（{hits} 次 x {perHit}）。");
            if (self != null)
                CombatUI.Instance?.AppendBattleLog($"{self.actorId} 使用 {displayName}，對 {target.actorId} 造成 {totalActual} 傷害");
        }

        for (int i = 0; i < extraEffects.Count; i++)
        {
            extraEffects[i]?.Apply(context);
        }
    }

    private bool HasAfflictedBonus => afflictedTargetMultiplier > 1.001f;

    // 原本沒有傷害、強化後才有的技能（麻痺），強化前後要講的話不一樣
    protected override bool UpgradeRewritesText => damage <= 0 && upgradedBonusDamage > 0;

    protected override string BuildDefaultText(bool upgraded)
    {
        List<string> lines = new List<string>();
        if (damage + (upgraded ? upgradedBonusDamage : 0) > 0 || scaleWithCasterAttackPower)
        {
            lines.Add((hitsAllEnemies ? "對所有敵人造成 {傷害} 點傷害" : "造成 {傷害} 點傷害")
                + (hitCount + upgradedBonusHits > 1 ? " {攻擊次數} 次。" : "。"));
        }

        if (HasAfflictedBonus)
            lines.Add("目標暈眩或有負面狀態時，改為造成 {加成傷害} 點。");
        lines.Add(JoinDefaultTexts(damageBonuses));
        if (overflowToNextEnemy)
            lines.Add("目標倒下時，剩下的攻擊會打向下一個敵人。");
        lines.Add(JoinDefaultTexts(extraEffects));

        lines.RemoveAll(string.IsNullOrEmpty);
        return string.Join("\n", lines);
    }

    protected override void CollectTextValues(SkillTextValues values)
    {
        int baseDamage = damage + (scaleWithCasterAttackPower && values.Caster != null ? values.Caster.EffectiveAttackPower : 0);
        values.AddDamage("傷害", baseDamage, upgradedBonusDamage);
        values.Add("攻擊次數", Mathf.Max(1, hitCount), upgradedBonusHits);
        if (HasAfflictedBonus)
        {
            values.AddDamage("加成傷害", baseDamage, upgradedBonusDamage, afflictedTargetMultiplier);
            values.Add("加成倍率", afflictedTargetMultiplier);
        }

        CollectPartValues(damageBonuses, values);
        CollectPartValues(extraEffects, values);
    }
}
