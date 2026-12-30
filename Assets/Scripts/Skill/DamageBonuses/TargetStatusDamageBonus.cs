using UnityEngine;

/// <summary>目標身上每一層負面狀態增加傷害（處決）。暈眩算一層。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/Target Status Stacks", fileName = "BON_TargetStatus")]
public class TargetStatusDamageBonus : DamageBonusDefinition
{
    [Min(0)] public int damagePerStack = 5;
    [Min(1)] public int maxStacks = 5;
    [Min(0)] public int upgradedBonusMaxStacks = 3;

    public override int Evaluate(SkillExecutionContext context)
    {
        if (context == null || context.target == null)
            return 0;

        return damagePerStack * Mathf.Min(maxStacks + (context.skillUpgraded ? upgradedBonusMaxStacks : 0), CombatTargetQuery.CountAfflictionStacks(context.target));
    }

    public override string DefaultText => "目標每有 1 層負面狀態，傷害增加 {每層傷害}（最多 {最多層數} 層，暈眩也算 1 層）。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("每層傷害", damagePerStack);
        values.Add("最多層數", maxStacks, upgradedBonusMaxStacks);
    }
}
