using UnityEngine;

/// <summary>蓄勢：在轉換點之前使用，過轉換點後這一筆的傷害與護盾提高。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Stroke Charge", fileName = "EFF_StrokeCharge")]
public class StrokeChargeEffectDefinition : SkillEffectDefinition
{
    [Range(0f, 2f)] public float afterCenterBonus = 0.5f;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.stroke == null)
            return;

        bool charged = context.stroke.TryCharge(afterCenterBonus);
        CombatUI.Instance?.AppendBattleLog(charged ? "蓄勢：過中心後的傷害和護盾提高" : "蓄勢：已過中心，沒有作用");
    }

    public override string DefaultText => "若在過中心前連到，這一筆過中心後的傷害和護盾 +{蓄勢加成}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("蓄勢加成", Mathf.RoundToInt(afterCenterBonus * 100f), suffix: "%");
    }
}
