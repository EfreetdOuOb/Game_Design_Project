using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skills/Damage Skill", fileName = "SK_Damage")]
public class DamageSkillDefinition : SkillDefinition
{
    public int damage = 20;
    public bool scaleWithCasterAttackPower = false;

    [Header("進階")]
    [Tooltip("攻擊次數（雙擊設 2）")]
    public int hitCount = 1;
    [Tooltip("是否對場上所有敵人生效（群體技能）")]
    public bool hitsAllEnemies = false;
    [Tooltip("多段攻擊途中目標死亡時，剩下的攻擊轉向下一個敵人（三連刺）")]
    public bool overflowToNextEnemy = false;
    [Tooltip("造成傷害後額外執行的效果（虛弱、麻痺、群體的易傷…）")]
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

    public override System.Collections.Generic.List<string> DescribeLines(bool upgraded)
    {
        var lines = new System.Collections.Generic.List<string>();
        int perHit = damage + (upgraded ? upgradedBonusDamage : 0);
        int hits = Mathf.Max(1, hitCount + (upgraded ? upgradedBonusHits : 0));
        string targetText = hitsAllEnemies ? "所有敵人" : "目標";

        if (perHit > 0 || scaleWithCasterAttackPower)
        {
            string amount = TooltipText.Damage(perHit) + (scaleWithCasterAttackPower ? " + 攻擊力" : string.Empty);
            lines.Add(hits > 1
                ? "對" + targetText + "造成 " + amount + " 點傷害，連續 " + TooltipText.Keyword(hits) + " 次"
                : "對" + targetText + "造成 " + amount + " 點傷害");
        }

        if (afflictedTargetMultiplier > 1.001f)
        {
            lines.Add("目標暈眩或有負面狀態時，傷害 ×" + TooltipText.Keyword(afflictedTargetMultiplier.ToString("0.##"))
                + "（每次 " + TooltipText.Damage(Mathf.RoundToInt(perHit * afflictedTargetMultiplier)) + "）");
        }

        for (int i = 0; i < damageBonuses.Count; i++)
        {
            string text = damageBonuses[i] != null ? damageBonuses[i].Describe(upgraded) : null;
            if (!string.IsNullOrEmpty(text))
                lines.Add(text);
        }

        if (overflowToNextEnemy)
            lines.Add("目標倒下時，剩下的攻擊轉向下一個敵人");

        for (int i = 0; i < extraEffects.Count; i++)
        {
            string text = extraEffects[i] != null ? extraEffects[i].Describe(upgraded) : null;
            if (!string.IsNullOrEmpty(text))
                lines.Add(text);
        }

        return lines;
    }

    public override System.Collections.Generic.List<string> DescribeUpgradeLines()
    {
        var lines = new System.Collections.Generic.List<string>();
        if (upgradedBonusDamage > 0)
            lines.Add("每次傷害 +" + TooltipText.Keyword(upgradedBonusDamage));
        if (upgradedBonusHits > 0)
            lines.Add("攻擊次數 +" + TooltipText.Keyword(upgradedBonusHits));

        for (int i = 0; i < damageBonuses.Count; i++)
        {
            string text = damageBonuses[i] != null ? damageBonuses[i].DescribeUpgrade() : null;
            if (!string.IsNullOrEmpty(text))
                lines.Add(text);
        }

        for (int i = 0; i < extraEffects.Count; i++)
        {
            string text = extraEffects[i] != null ? extraEffects[i].DescribeUpgrade() : null;
            if (!string.IsNullOrEmpty(text))
                lines.Add(text);
        }

        return lines;
    }
}
