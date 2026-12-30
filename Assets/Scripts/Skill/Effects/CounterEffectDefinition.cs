using UnityEngine;

/// <summary>反震：這回合敵人的攻擊被完全擋下時，把那次傷害打回去。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Counter", fileName = "EFF_Counter")]
public class CounterEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int cap = 24;
    [Min(0)] public int upgradedBonusCap = 8;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
            return;

        float point = context.stroke != null ? context.stroke.PointBonus : 0f;
        context.self.ArmCounter(cap + (context.skillUpgraded ? upgradedBonusCap : 0), 1f + point);
    }

    public override string DefaultText => "這回合敵人的攻擊被完全擋下時打回去，最多 {反傷上限}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("反傷上限", cap, upgradedBonusCap);
    }
}
