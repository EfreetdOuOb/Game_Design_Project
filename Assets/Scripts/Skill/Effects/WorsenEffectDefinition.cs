using System.Collections.Generic;
using UnityEngine;

/// <summary>惡化：每「種」負面狀態造成傷害（暈眩算一種），然後每種各加 1 層（暈眩不加）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Worsen", fileName = "EFF_Worsen")]
public class WorsenEffectDefinition : SkillEffectDefinition
{
    [Min(0)] public int damagePerKind = 4;
    [Min(0)] public int upgradedBonusDamage = 2;

    public override bool UsesPointBonus => true;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || !CombatTargetQuery.IsAlive(context.target))
            return;

        CombatActor target = context.target;
        List<string> kinds = new List<string>();
        for (int i = 0; i < target.ActiveDebuffs.Count; i++)
            kinds.Add(target.ActiveDebuffs[i].debuffId);

        EnemyPoise poise = CombatTargetQuery.FindPoise(target);
        int count = kinds.Count + (poise != null && poise.IsStunned ? 1 : 0);
        if (count == 0)
            return;

        int perKind = damagePerKind + (context.skillUpgraded ? upgradedBonusDamage : 0);
        int dealt = DamageCalculator.Deal(new DamageRequest(context.self, target, perKind * count)).HpLoss;
        if (context.report != null)
            context.report.totalDamageDealt += dealt;

        if (!CombatTargetQuery.IsAlive(target))
            return;

        // 踩中光點時加的易傷、麻痺也是 2 倍（毒在 ApplyPoison 裡算）；虛弱仍是 +1
        foreach (string kind in kinds)
        {
            if (kind == CombatActor.PoisonDebuffId)
                StrokeRules.ApplyPoison(target, 1, context.stroke);
            else if (kind == CombatActor.ParalysisDebuffId)
                ParalysisEffectDefinition.AddStacks(target, context.LightFactor, 1);
            else
                target.ApplyDebuff(kind, kind == CombatActor.VulnerableDebuffId ? context.LightFactor : 1, Mathf.Max(1, target.GetDebuffTurns(kind)));
        }
    }

    public override string DefaultText => "每種負面狀態造成 {每種傷害} 點傷害，然後各加 1 層。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.AddDamage("每種傷害", damagePerKind, upgradedBonusDamage);
    }
}
