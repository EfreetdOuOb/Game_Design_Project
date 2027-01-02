using UnityEngine;

/// <summary>蓄能：放在中心前，過中心時依中心前連了幾點得護盾；放在中心後只有少量護盾。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Center Shield", fileName = "EFF_CenterShield")]
public class CenterShieldEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int perPoint = 3;
    [Min(0)] public int cap = 18;
    [Min(0)] public int upgradedBonusCap = 6;
    [Min(0)] public int afterCenterShield = 2;

    public override bool IsDefensive => true;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null || context.stroke == null)
            return;

        if (context.stroke.PassedCenter)
        {
            CombatActionResolver.GrantShield(context.self, afterCenterShield);
            return;
        }

        int before = context.stroke.PointsBeforeCenter;
        if (before > 0)
            context.stroke.QueueCenterShield(Mathf.Min(before * perPoint, cap + (context.skillUpgraded ? upgradedBonusCap : 0)));
    }

    public override string DefaultText => "過中心時，中心前每連 1 點獲得 {每點護盾} 點護盾。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("每點護盾", perPoint);
        values.Add("護盾上限", cap, upgradedBonusCap);
        values.Add("中心後護盾", afterCenterShield);
    }
}
