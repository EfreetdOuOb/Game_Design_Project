using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Vulnerable", fileName = "EFF_Vulnerable")]
public class VulnerableEffectDefinition : SkillEffectDefinition
{
    [Min(1)] public int stacks = 1;
    [Min(0), Tooltip("技能升級後額外增加的層數")]
    public int upgradedBonusStacks = 1;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.target == null)
            return;

        int total = (stacks + (context.skillUpgraded ? upgradedBonusStacks : 0)) * context.LightFactor;
        context.target.ApplyDebuff(CombatActor.VulnerableDebuffId, total, 0);
        context.report?.appliedDebuffs.Add(CombatActor.VulnerableDebuffId);
    }

    public override string DefaultText => "施加 {易傷層數} 層易傷：下一次受到的傷害變 2 倍。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("易傷層數", stacks, upgradedBonusStacks);
    }
}
