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

    public override string DefaultText => "這一筆在它之前每打中敵人 1 下，傷害增加 {每下傷害}（最多 {最多下數} 下）。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("每下傷害", damagePerHit, upgradedBonusPerHit);
        values.Add("最多下數", maxHits);
    }
}
