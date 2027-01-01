using UnityEngine;

/// <summary>
/// 削韌：直接扣目標的韌性，不用累積攻擊點。扣到 0 時的暈眩、炸彈反打都由 <see cref="EnemyPoise"/> 處理；
/// 目標已經暈眩時不會再扣，避免一直被暈住。
/// </summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Poise Break", fileName = "EFF_PoiseBreak")]
public class PoiseBreakEffectDefinition : SkillEffectDefinition
{
    [Min(1), Tooltip("扣幾點韌性")]
    public int poiseDamage = 1;

    [Min(0), Tooltip("技能升級後多扣幾點")]
    public int upgradedBonusPoiseDamage = 1;

    [Tooltip("條件達成才削韌（重錘）")]
    public SkillCondition condition = SkillCondition.None;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || !CombatTargetQuery.IsAlive(context.target))
            return;

        if (!SkillConditions.IsMet(condition, context))
            return;

        EnemyPoise poise = CombatTargetQuery.FindPoise(context.target);
        if (poise == null)
        {
            Debug.LogWarning($"[技能效果] 削韌：{context.target.actorId} 身上沒有 EnemyPoise");
            return;
        }

        poise.ReducePoise((poiseDamage + (context.skillUpgraded ? upgradedBonusPoiseDamage : 0)) * context.LightFactor);
    }

    public override string DefaultText => "削減目標 {韌性削減} 點韌性。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("韌性削減", poiseDamage, upgradedBonusPoiseDamage);
    }
}
