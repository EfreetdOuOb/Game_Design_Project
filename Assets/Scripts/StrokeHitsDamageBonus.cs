using UnityEngine;

/// <summary>這一筆前面每打中一下就增加傷害（收招）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Damage Bonus/Stroke Hits", fileName = "BON_StrokeHits")]
public class StrokeHitsDamageBonus : DamageBonusDefinition
{
    [Min(0)] public int damagePerHit = 4;
    [Min(1)] public int maxHits = 6;

    [Header("升級")]
    [Min(0)] public int upgradedBonusPerHit = 2;

    private int PerHit(bool upgraded) => damagePerHit + (upgraded ? upgradedBonusPerHit : 0);

    public override int Evaluate(SkillExecutionContext context)
    {
        if (context == null || context.stroke == null)
            return 0;

        return PerHit(context.skillUpgraded) * Mathf.Min(maxHits, context.stroke.HitsLanded);
    }

    public override string Describe(bool upgraded)
    {
        return "這一筆前面每打中 1 下，傷害 +" + TooltipText.Damage(PerHit(upgraded)) + "（最多算 " + maxHits + " 下）";
    }

    public override string DescribeUpgrade()
    {
        return upgradedBonusPerHit > 0 ? "每打中 1 下的加成再 +" + TooltipText.Keyword(upgradedBonusPerHit) : null;
    }
}
