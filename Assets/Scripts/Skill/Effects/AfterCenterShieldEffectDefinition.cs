using UnityEngine;

/// <summary>過了轉換點之後使用才會獲得的護盾（共鳴）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/After Center Shield", fileName = "EFF_AfterCenterShield")]
public class AfterCenterShieldEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int shield = 8;

    public override bool IsDefensive => true;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null || context.stroke == null || !context.stroke.PassedCenter)
            return;

        int added = CombatActionResolver.GrantShield(context.self, shield);
        if (context.report != null)
            context.report.totalDefenseAdded += added;
    }

    public override string DefaultText => "如果這一筆已經先經過轉換點，獲得 {轉換後護盾} 點護盾。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("轉換後護盾", shield);
    }
}
