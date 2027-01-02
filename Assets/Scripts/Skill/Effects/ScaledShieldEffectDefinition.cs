using UnityEngine;

/// <summary>護盾量依這一筆打中幾下（迴身）或目標的毒（毒霧）決定。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Scaled Shield", fileName = "EFF_ScaledShield")]
public class ScaledShieldEffectDefinition : SkillEffectDefinition
{
    public enum Source { StrokeHits, TargetPoison }

    public Source source;
    [Min(0)] public int perUnit = 2;
    [Min(0)] public int cap = 16;
    [Min(0)] public int upgradedBonusCap = 8;

    public override bool IsDefensive => true;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
            return;

        int units = source == Source.StrokeHits
            ? (context.stroke != null ? context.stroke.HitsLanded : 0)
            : (context.target != null ? context.target.PoisonStacks : 0);
        int shield = Mathf.Min(units * perUnit, cap + (context.skillUpgraded ? upgradedBonusCap : 0));
        int added = CombatActionResolver.GrantShield(context.self, shield);
        if (context.report != null)
            context.report.totalDefenseAdded += added;
    }

    public override string DefaultText => "獲得護盾（每單位 {每單位護盾}，最多 {護盾上限}）。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("每單位護盾", perUnit);
        values.Add("護盾上限", cap, upgradedBonusCap);
    }
}
