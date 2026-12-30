using UnityEngine;

/// <summary>用掉目標全部的毒（毒爆）。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Consume Poison", fileName = "EFF_ConsumePoison")]
public class ConsumePoisonEffectDefinition : SkillEffectDefinition
{
    public override void Apply(SkillExecutionContext context)
    {
        if (context != null && context.target != null)
            context.target.ClearPoison();
    }

    public override string DefaultText => "用掉全部的毒。";
}
