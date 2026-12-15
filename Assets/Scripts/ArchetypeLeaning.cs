/// <summary>
/// 判斷玩家這一局想走哪個流派。只看玩家「自己做的決定」：戰鬥獎勵選了什麼、冥想強化了什麼。
/// 起始技能不算，不然起始技能最多的流派會讓每一局都往同一邊偏。
/// </summary>
public static class ArchetypeLeaning
{
    private const int PickScore = 2;      // 選進技能池
    private const int UpgradeScore = 1;   // 冥想強化

    /// <summary>回傳分數最高的流派；同分就全部回傳，還沒做過選擇則是 None。</summary>
    public static SkillArchetype Resolve(PlayerSkillPool pool)
    {
        if (pool == null)
            return SkillArchetype.None;

        SkillArchetype best = SkillArchetype.None;
        int bestScore = 0;

        for (int i = 0; i < SkillArchetypes.All.Length; i++)
        {
            SkillArchetype archetype = SkillArchetypes.All[i];
            int score = Score(pool, archetype);
            if (score <= 0 || score < bestScore)
                continue;

            best = score > bestScore ? archetype : best | archetype;
            bestScore = score;
        }

        return best;
    }

    private static int Score(PlayerSkillPool pool, SkillArchetype archetype)
    {
        int score = 0;
        for (int i = 0; i < pool.Picked.Count; i++)
        {
            if ((pool.Picked[i].archetype & archetype) != 0)
                score += PickScore;
        }

        SkillUpgradeManager upgrades = SkillUpgradeManager.Instance;
        for (int i = 0; upgrades != null && i < pool.Owned.Count; i++)
        {
            if ((pool.Owned[i].archetype & archetype) != 0 && upgrades.IsUpgraded(pool.Owned[i].skillId))
                score += UpgradeScore;
        }

        return score;
    }
}
