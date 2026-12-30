using UnityEngine;

/// <summary>磨刃：這一筆之後每一下攻擊的基礎傷害提高。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Sharpen", fileName = "EFF_Sharpen")]
public class SharpenEffectDefinition : SkillEffectDefinition
{
    [Min(1)] public int bonus = 2;
    [Min(0)] public int upgradedBonus = 1;

    public override void Apply(SkillExecutionContext context)
    {
        // 加成在一筆結束時清掉
        if (context == null || context.self == null || context.stroke == null)
            return;

        context.self.AddHitDamageBonus(bonus + (context.skillUpgraded ? upgradedBonus : 0));
        CombatUI.Instance?.AppendBattleLog($"磨刃：這一筆每次命中傷害 +{context.self.HitDamageBonus}");
    }

    public override string DefaultText => "這一筆之後，你每一下攻擊的傷害增加 {磨刃傷害}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("磨刃傷害", bonus, upgradedBonus);
    }
}
