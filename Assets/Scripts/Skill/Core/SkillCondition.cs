/// <summary>技能「條件達成」的判斷，傷害加成和效果共用。</summary>
public enum SkillCondition
{
    [UnityEngine.InspectorName("沒有條件")] None,
    [UnityEngine.InspectorName("目標有負面狀態")] TargetAfflicted,
    [UnityEngine.InspectorName("過轉換點後")] AfterCenter,
    [UnityEngine.InspectorName("目標暈眩中")] TargetStunned,
    [UnityEngine.InspectorName("順位和光點數字相同")] OnLightOrder,
    [UnityEngine.InspectorName("過中心前後點數一樣多")] BalancedCenter,
    [UnityEngine.InspectorName("走上回合走過的同一段")] LastSegment
}

public static class SkillConditions
{
    public static bool IsMet(SkillCondition condition, SkillExecutionContext context)
    {
        if (condition == SkillCondition.None)
            return true;
        if (context == null)
            return false;

        switch (condition)
        {
            case SkillCondition.TargetAfflicted:
                return CombatTargetQuery.CountAfflictionStacks(context.target) > 0;
            case SkillCondition.TargetStunned:
                EnemyPoise poise = CombatTargetQuery.FindPoise(context.target);
                return poise != null && poise.IsStunned;
            case SkillCondition.AfterCenter:
                return context.stroke != null && context.stroke.PassedCenter;
            case SkillCondition.OnLightOrder:
                return context.stroke != null && context.stroke.OnLightOrder;
            case SkillCondition.BalancedCenter:
                return context.stroke != null && context.stroke.BalancedAroundCenter;
            case SkillCondition.LastSegment:
                return context.stroke != null && context.stroke.OnLastSegment;
            default:
                return false;
        }
    }
}
