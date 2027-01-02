using UnityEngine;

/// <summary>反震：這回合敵人的攻擊被完全擋下時，把那次傷害打回去。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Counter", fileName = "EFF_Counter")]
public class CounterEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int cap = 24;
    [Min(0)] public int upgradedBonusCap = 8;
    [Min(0), Tooltip("打回去的傷害是擋下那一下的幾倍；上限套在乘完之後")] public float multiplier = 1.5f;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
            return;

        float point = context.stroke != null ? context.stroke.PointBonus : 0f;
        context.self.ArmCounter(cap + (context.skillUpgraded ? upgradedBonusCap : 0), 1f + point, multiplier);
    }

    public override string DefaultText => "這回合敵人的攻擊被完全擋下時，打回 {反傷倍率} 倍，最多 {反傷上限}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("反傷上限", cap, upgradedBonusCap);
        values.Add("反傷倍率", multiplier);
    }
}
