using UnityEngine;

/// <summary>埋雷：在隨機一個空的點放一顆炸彈。到時間沒處理一樣會炸玩家。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Mine", fileName = "EFF_Mine")]
public class MineEffectDefinition : SkillEffectDefinition
{
    [Min(1)] public int countdown = 3;

    public override void Apply(SkillExecutionContext context)
    {
        context?.stroke?.MinePlacer?.Invoke(countdown);
    }

    public override string DefaultText => "在隨機一個空的點放 1 顆炸彈，倒數 {倒數}。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("倒數", countdown);
        values.Add("炸彈上限", BattleBombManager.Instance != null ? BattleBombManager.Instance.MaxActiveBombs : 3);
    }
}
