using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Defense Buff", fileName = "EFF_DefenseBuff")]
public class DefenseBuffEffectDefinition : SkillEffectDefinition
{
    public int defenseBonus = 5;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
        {
            return;
        }

        int added = CombatActionResolver.GrantShield(context.self, defenseBonus);
        if (context.report != null)
        {
            context.report.totalDefenseAdded += added;
        }
        Debug.Log($"[技能效果] 防禦增益效果觸發，增加 {added}。");
    }

    public override string DefaultText => "獲得 {護盾} 點護盾。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("護盾", defenseBonus);
    }
}
