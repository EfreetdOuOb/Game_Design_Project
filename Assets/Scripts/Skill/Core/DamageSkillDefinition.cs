using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "GestureCombat/Skills/Damage Skill", fileName = "SK_Damage")]
public class DamageSkillDefinition : SkillDefinition
{
    public override bool HitsEnemy => true;
    public override bool IsDefensive => extraEffects.Exists(e => e != null && e.IsDefensive);

    public override bool UsesPointBonus(bool upgraded) =>
        damage + (upgraded ? upgradedBonusDamage : 0) > 0 || scaleWithCasterAttackPower
        || damageBonuses.Exists(b => b != null) || extraEffects.Exists(e => e != null && e.UsesPointBonus);

    public sealed class AnimationExecution
    {
        internal SkillExecutionContext context;
        internal int baseHitCount;
        internal int upgradedBonusHitCount;
        internal int hitsApplied;
        internal int baseHitsApplied;
        internal int damagePerHit;
        internal int totalDamage;
        internal CombatActor lastHit;
    }

    public int damage = 20;
    public bool scaleWithCasterAttackPower = false;

    [Header("進階")]
    [Tooltip("攻擊次數（雙擊設 2）")]
    public int hitCount = 1;
    [Tooltip("是否對場上所有敵人生效（範圍技能）")]
    public bool hitsAllEnemies = false;
    [Tooltip("多段攻擊時，每一下輪流打不同的敵人（三連刺）；只有一隻時全打同一隻")]
    [FormerlySerializedAs("overflowToNextEnemy")]
    public bool rotatesTargets = false;
    [Tooltip("打中目標時，其他敵人受到幾成傷害（重錘、毒爆）；0 = 不會")]
    [Range(0f, 1f)] public float splashRatio = 0f;
    [Tooltip("什麼情況下才波及其他敵人")]
    public SkillCondition splashCondition = SkillCondition.None;
    [Tooltip("造成傷害後額外執行的效果（虛弱、麻痺、削韌…）")]
    public List<SkillEffectDefinition> extraEffects = new List<SkillEffectDefinition>();

    [Header("條件加成")]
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
            damagePerHit = damagePerHit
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
        CombatActor target = NextHitTarget(context, execution.lastHit);
        if (target == null)
            return false;

        execution.lastHit = target;
        int hpLoss = HitWithSplash(context, target, execution.damagePerHit);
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

    // 下一下打誰：第一下打目標；輪流的技能接著打隊伍裡的下一隻，繞回來為止。沒有人可打回傳 null
    private CombatActor NextHitTarget(SkillExecutionContext context, CombatActor lastHit)
    {
        if (!rotatesTargets || context.allEnemies == null)
            return CombatTargetQuery.IsAlive(context.target) ? context.target : null;
        if (lastHit == null && CombatTargetQuery.IsAlive(context.target))
            return context.target;

        IReadOnlyList<CombatActor> enemies = context.allEnemies;
        CombatActor from = lastHit != null ? lastHit : context.target;
        int start = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] == from)
                start = i + 1;
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            CombatActor next = enemies[(start + i) % enemies.Count];
            if (CombatTargetQuery.IsAlive(next))
                return next;
        }

        return null;
    }

    // 打一下，條件達成時其他敵人一起受傷。回傳全部扣掉的血
    private int HitWithSplash(SkillExecutionContext context, CombatActor target, int perHit)
    {
        int hpLoss = DamageCalculator.Deal(new DamageRequest(context.self, target, perHit)).HpLoss;
        if (splashRatio <= 0f || perHit <= 0 || context.allEnemies == null || !SkillConditions.IsMet(splashCondition, context))
            return hpLoss;

        List<CombatActor> others = new List<CombatActor>(context.allEnemies);
        foreach (CombatActor other in others)
        {
            if (other != target && CombatTargetQuery.IsAlive(other))
                hpLoss += DamageCalculator.Deal(new DamageRequest(context.self, other, perHit, splashRatio)).HpLoss;
        }

        return hpLoss;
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

        int totalActual = 0;
        CombatActor lastHit = null;
        for (int i = 0; i < hits; i++)
        {
            CombatActor hit = NextHitTarget(context, lastHit);
            if (hit == null)
                break;

            lastHit = hit;
            totalActual += HitWithSplash(context, hit, perHit);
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

        lines.Add(JoinDefaultTexts(damageBonuses));
        if (rotatesTargets)
            lines.Add("有多個敵人時，每一下輪流打不同的敵人。");
        lines.Add(JoinDefaultTexts(extraEffects));
        if (splashRatio > 0f)
            lines.Add("其他敵人受到 {波及比例} 傷害。");

        lines.RemoveAll(string.IsNullOrEmpty);
        return string.Join("\n", lines);
    }

    protected override void CollectTextValues(SkillTextValues values)
    {
        int baseDamage = damage + (scaleWithCasterAttackPower && values.Caster != null ? values.Caster.EffectiveAttackPower : 0);
        values.AddDamage("傷害", baseDamage, upgradedBonusDamage);
        values.Add("攻擊次數", Mathf.Max(1, hitCount), upgradedBonusHits);
        if (splashRatio > 0f)
            values.Add("波及比例", splashRatio * 100f, 0f, "%");
        for (int i = 0; i < damageBonuses.Count; i++)
        {
            // 條件達成時的總傷害
            if (damageBonuses[i] is ConditionDamageBonus condition)
                values.AddDamage("加成傷害", baseDamage + condition.bonus, upgradedBonusDamage + condition.upgradedBonus);
        }

        CollectPartValues(damageBonuses, values);
        CollectPartValues(extraEffects, values);
    }
}
