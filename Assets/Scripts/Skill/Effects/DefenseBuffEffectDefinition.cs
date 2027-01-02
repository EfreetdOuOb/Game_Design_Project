using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Defense Buff", fileName = "EFF_DefenseBuff")]
public class DefenseBuffEffectDefinition : SkillEffectDefinition
{
    public int defenseBonus = 5;
    [Min(0)] public int upgradedBonus;

    [Header("條件達成時多給")]
    public SkillCondition condition = SkillCondition.None;
    [Min(0)] public int conditionBonus;
    [Min(0)] public int upgradedConditionBonus;

    public override bool IsDefensive => true;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
        {
            return;
        }

        int amount = defenseBonus + (context.skillUpgraded ? upgradedBonus : 0);
        if (condition != SkillCondition.None && SkillConditions.IsMet(condition, context))
            amount += conditionBonus + (context.skillUpgraded ? upgradedConditionBonus : 0);

        int added = CombatActionResolver.GrantShield(context.self, amount);
        if (context.report != null)
        {
            context.report.totalDefenseAdded += added;
        }
        Debug.Log($"[技能效果] 防禦增益效果觸發，增加 {added}。");
    }

    public override string DefaultText => "獲得 {護盾} 點護盾。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("護盾", defenseBonus, upgradedBonus);
        if (condition != SkillCondition.None)
            values.Add("條件護盾", defenseBonus + conditionBonus, upgradedBonus + upgradedConditionBonus);
    }
}
