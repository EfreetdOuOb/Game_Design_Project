using UnityEngine;

/// <summary>過了轉換點之後使用才會獲得的護盾（共鳴）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/After Center Shield", fileName = "EFF_AfterCenterShield")]
public class AfterCenterShieldEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int shield = 8;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null || context.stroke == null || !context.stroke.PassedCenter)
            return;

        int added = CombatActionResolver.GrantShield(context.self, shield);
        if (context.report != null)
            context.report.totalDefenseAdded += added;
    }

    public override string Describe(bool upgraded)
    {
        return "過" + TooltipText.Keyword("轉換點") + "之後使用，獲得 " + TooltipText.Shield(shield) + " 點護盾";
    }
}
