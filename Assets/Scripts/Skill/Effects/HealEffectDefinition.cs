using UnityEngine;

[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Heal", fileName = "EFF_Heal")]
public class HealEffectDefinition : SkillEffectDefinition
{
    public int healAmount = 10;

    [Header("升級")]
    [Tooltip("技能升級後，額外增加的立即回復量（補血技能用）")]
    public int upgradedBonusHeal = 0;

    [Tooltip("技能升級後，改為「持續回血」而非立即回血（大補技能用）")]
    public bool upgradedBecomesRegen = false;
    public int regenPerTurn = 10;
    public int regenTurns = 3;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
        {
            return;
        }

        if (context.skillUpgraded && upgradedBecomesRegen)
        {
            context.self.AddRegen(regenPerTurn, regenTurns);
            Debug.Log($"[技能效果] 治療效果（升級）：改為持續回血，每回合 {regenPerTurn}，持續 {regenTurns} 回合");
            return;
        }

        int finalHeal = healAmount + (context.skillUpgraded ? upgradedBonusHeal : 0);
        int actualHeal = context.self.Heal(finalHeal);
        if (context.report != null)
        {
            context.report.totalHealDone += actualHeal;
        }
        Debug.Log($"[技能效果] 治療效果觸發，回復 {finalHeal}（升級={context.skillUpgraded}）。");
    }

    public override string DefaultText => upgradedBecomesRegen
        ? "回復 {回復量} 點生命（強化後改為每回合回復 {每回合回復} 點，持續 {回復回合} 回合）。"
        : "回復 {回復量} 點生命。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("回復量", healAmount, upgradedBonusHeal);
        if (upgradedBecomesRegen)
        {
            values.Add("每回合回復", regenPerTurn);
            values.Add("回復回合", regenTurns);
        }
    }
}
