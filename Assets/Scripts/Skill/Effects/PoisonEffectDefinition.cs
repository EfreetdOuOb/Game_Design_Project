using UnityEngine;

/// <summary>對目標上毒（淬毒、潛伏、循跡）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Poison", fileName = "EFF_Poison")]
public class PoisonEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int stacks = 3;
    [Min(0)] public int upgradedBonusStacks = 2;

    [Header("條件達成時多上幾層")]
    public SkillCondition condition = SkillCondition.None;
    [Min(0)] public int conditionStacks;
    [Min(0)] public int upgradedBonusConditionStacks;

    [Tooltip("潛伏：這回合毒不扣血也不減少，下回合毒的傷害 2 倍")]
    public bool suspend;

    public override bool ReadsLastSegment => condition == SkillCondition.LastSegment;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || !CombatTargetQuery.IsAlive(context.target))
            return;

        int total = stacks + (context.skillUpgraded ? upgradedBonusStacks : 0);
        if (condition != SkillCondition.None && SkillConditions.IsMet(condition, context))
            total = stacks + conditionStacks + (context.skillUpgraded ? upgradedBonusConditionStacks : 0);

        StrokeRules.ApplyPoison(context.target, total, context.stroke);
        if (suspend)
            context.target.SuspendPoison();
        context.report?.appliedDebuffs.Add($"毒({total}層)");
    }

    public override string DefaultText => "施加 {毒層數} 層毒。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("毒層數", stacks, upgradedBonusStacks);
        if (condition != SkillCondition.None)
            values.Add("條件毒層數", stacks + conditionStacks, upgradedBonusConditionStacks);
    }
}
