using UnityEngine;

/// <summary>過了轉換點之後使用才有的傷害加成（共鳴）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/After Center", fileName = "BON_AfterCenter")]
public class AfterCenterDamageBonus : DamageBonusDefinition
{
    [Min(0)] public int bonusDamage = 8;

    public override int Evaluate(SkillExecutionContext context)
    {
        return context != null && context.stroke != null && context.stroke.PassedCenter ? bonusDamage : 0;
    }

    public override string Describe(bool upgraded)
    {
        return "過" + TooltipText.Keyword("轉換點") + "之後使用，傷害 +" + TooltipText.Damage(bonusDamage);
    }
}
