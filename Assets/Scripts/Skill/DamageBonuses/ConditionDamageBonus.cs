using UnityEngine;

/// <summary>條件達成時傷害增加（背刺、重錘、追擊、均衡、共鳴）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/Condition", fileName = "BON_Condition")]
public class ConditionDamageBonus : DamageBonusDefinition
{
    public SkillCondition condition = SkillCondition.TargetAfflicted;
    [Min(0)] public int bonus = 10;
    [Min(0), Tooltip("強化後條件達成時再多加")] public int upgradedBonus;

    public override int Evaluate(SkillExecutionContext context)
    {
        if (!SkillConditions.IsMet(condition, context))
            return 0;

        return bonus + (context.skillUpgraded ? upgradedBonus : 0);
    }

    public override string DefaultText => "條件達成時傷害增加 {條件傷害}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("條件傷害", bonus, upgradedBonus);
    }
}
