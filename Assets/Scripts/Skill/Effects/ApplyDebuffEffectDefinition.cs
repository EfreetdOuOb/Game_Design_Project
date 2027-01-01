using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Apply Debuff", fileName = "EFF_ApplyDebuff")]
public class ApplyDebuffEffectDefinition : SkillEffectDefinition
{
    public string debuffId = "Burn";
    public int stacks = 1;
    public int durationTurns = 2;

    public override bool IsDefensive => debuffId == CombatActor.WeakDebuffId;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.target == null || string.IsNullOrEmpty(debuffId))
        {
            return;
        }

        context.target.ApplyDebuff(debuffId, stacks, durationTurns);
        if (context.report != null)
        {
            context.report.appliedDebuffs.Add($"{debuffId}(層數:{stacks},回合:{durationTurns})");
        }
        Debug.Log($"[技能效果] Debuff 效果觸發，套用 {debuffId}，層數={stacks}，持續回合={durationTurns}。");
    }

    public override string DefaultText => "施加 {狀態層數} 層" + CombatCatalog.GetStatus(debuffId).displayName + "，持續 {狀態回合} 回合。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("狀態層數", stacks);
        values.Add("狀態回合", durationTurns);
    }
}
