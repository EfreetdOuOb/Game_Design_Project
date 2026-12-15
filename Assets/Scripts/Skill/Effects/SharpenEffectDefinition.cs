using UnityEngine;

/// <summary>磨刃：本場戰鬥每一下攻擊的基礎傷害提高，可累加到上限。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Sharpen", fileName = "EFF_Sharpen")]
public class SharpenEffectDefinition : SkillEffectDefinition
{
    [Min(1)] public int damagePerStack = 2;
    [Min(1)] public int stacks = 1;
    [Min(1)] public int maxStacks = 3;

    [Header("升級")]
    [Min(0)] public int upgradedBonusStacks = 1;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.self == null)
            return;

        int gained = damagePerStack * (stacks + (context.skillUpgraded ? upgradedBonusStacks : 0));
        context.self.AddHitDamageBonus(gained, damagePerStack * maxStacks);
        CombatUI.Instance?.AppendBattleLog($"磨刃：本場每次命中傷害 +{context.self.HitDamageBonus}");
    }

    public override string DefaultText => "本場戰鬥中，你每一下攻擊的傷害增加 {磨刃傷害}（最多累積到 {磨刃上限}）。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("磨刃傷害", damagePerStack * stacks, damagePerStack * upgradedBonusStacks);
        values.Add("磨刃上限", damagePerStack * maxStacks);
    }
}
