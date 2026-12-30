using UnityEngine;

/// <summary>依自己的護盾（盾擊）或目標的毒（毒爆）決定傷害。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/Resource", fileName = "BON_Resource")]
public class ResourceDamageBonus : DamageBonusDefinition
{
    public enum Source { SelfShield, TargetPoison }

    public Source source;
    [Min(0)] public int perUnit = 1;
    [Min(0)] public int upgradedBonusPerUnit;
    [Min(0)] public int minimum;
    [Min(0), Tooltip("0 = 沒有上限")] public int cap;
    [Min(0)] public int upgradedBonusCap;

    public override int Evaluate(SkillExecutionContext context)
    {
        if (context == null)
            return 0;

        int units = source == Source.SelfShield
            ? (context.self != null ? context.self.shield : 0)
            : (context.target != null ? context.target.PoisonStacks : 0);
        int damage = units * (perUnit + (context.skillUpgraded ? upgradedBonusPerUnit : 0));
        if (cap > 0)
            damage = Mathf.Min(damage, cap + (context.skillUpgraded ? upgradedBonusCap : 0));

        return Mathf.Max(minimum, damage);
    }

    public override string DefaultText => source == Source.SelfShield
        ? "造成等於目前護盾的傷害。"
        : "每層毒造成 {每層傷害} 點傷害。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("每層傷害", perUnit, upgradedBonusPerUnit);
        values.Add("最少傷害", minimum);
        values.Add("傷害上限", cap, upgradedBonusCap);
    }
}
