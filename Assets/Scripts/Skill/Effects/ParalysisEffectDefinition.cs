using UnityEngine;

/// <summary>
/// 麻痺：在目標身上累積麻痺層數，滿層就消耗掉並讓目標暈眩、跳過行動。沒有機率，玩家可以事先算好。
/// 透過 EnemyPoise.ApplyStun 實作，不需要先打破韌性。層數不會隨回合消失。
/// </summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Paralysis", fileName = "EFF_Paralysis")]
public class ParalysisEffectDefinition : SkillEffectDefinition
{
    [Min(1), Tooltip("每次施加幾層")]
    public int stacks = 1;

    [Min(1), Tooltip("滿層時讓敵人暈眩幾回合")]
    public int stunTurns = 1;

    // 幾層發作 = 狀態資產「麻痺」的層數上限
    private static int StacksToStun => Mathf.Max(1, CombatCatalog.GetStatus(CombatActor.ParalysisDebuffId).maxStacks);

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || !CombatTargetQuery.IsAlive(context.target))
            return;

        int total = stacks * context.LightFactor;
        context.report?.appliedDebuffs.Add($"麻痺({total}層)");
        AddStacks(context.target, total, stunTurns);
    }

    /// <summary>加麻痺層數，滿了就暈眩並歸零</summary>
    public static void AddStacks(CombatActor target, int stacks, int stunTurns)
    {
        EnemyPoise poise = CombatTargetQuery.FindPoise(target);
        if (poise == null)
        {
            Debug.LogWarning($"[技能效果] 麻痺：{target.actorId} 身上沒有 EnemyPoise");
            return;
        }

        target.ApplyDebuff(CombatActor.ParalysisDebuffId, stacks, 0);
        if (target.GetDebuffStacks(CombatActor.ParalysisDebuffId) < StacksToStun)
            return;

        target.RemoveDebuff(CombatActor.ParalysisDebuffId);
        poise.ApplyStun(stunTurns);
    }

    public override string DefaultText => "施加 {麻痺層數} 層麻痺，累積 {發作層數} 層時目標暈眩 {暈眩回合} 回合，跳過行動。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("麻痺層數", stacks);
        values.Add("發作層數", StacksToStun);
        values.Add("暈眩回合", stunTurns);
    }
}
