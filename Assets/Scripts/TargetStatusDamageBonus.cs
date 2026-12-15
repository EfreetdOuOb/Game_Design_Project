using UnityEngine;

/// <summary>目標身上每一層負面狀態增加傷害（處決）。暈眩算一層。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/Target Status Stacks", fileName = "BON_TargetStatus")]
public class TargetStatusDamageBonus : DamageBonusDefinition
{
    [Min(0)] public int damagePerStack = 5;
    [Min(1)] public int maxStacks = 5;

    public override int Evaluate(SkillExecutionContext context)
    {
        if (context == null || context.target == null)
            return 0;

        return damagePerStack * Mathf.Min(maxStacks, CombatTargetQuery.CountAfflictionStacks(context.target));
    }

    public override string Describe(bool upgraded)
    {
        return "目標每有 1 層負面狀態，傷害 +" + TooltipText.Damage(damagePerStack)
            + "（最多算 " + maxStacks + " 層，暈眩也算 1 層）";
    }
}
