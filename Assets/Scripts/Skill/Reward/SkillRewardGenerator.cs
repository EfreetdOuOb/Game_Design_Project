using System.Collections.Generic;

/// <summary>
/// 依玩家傾向的流派抽技能：先用 leanChance 的機率「只從傾向的流派抽」，沒中就從全部候選裡平均抽，
/// 所以其他流派永遠有機會出現。只給戰鬥獎勵用（法陣抽技能走 SkillDrawBag）。
/// </summary>
public static class LeaningSkillPicker
{
    private static readonly List<SkillDefinition> LeaningCandidates = new List<SkillDefinition>();

    /// <summary>從候選裡抽一個並移除；候選是空的就回傳 null</summary>
    public static SkillDefinition Take(List<SkillDefinition> candidates, SkillArchetype leaning, float leanChance, System.Random random)
    {
        if (candidates.Count == 0)
            return null;

        List<SkillDefinition> source = candidates;
        if (leaning != SkillArchetype.None && random.NextDouble() < leanChance)
        {
            LeaningCandidates.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                if ((candidates[i].archetype & leaning) != 0)
                    LeaningCandidates.Add(candidates[i]);
            }

            if (LeaningCandidates.Count > 0)
                source = LeaningCandidates;
        }

        SkillDefinition choice = source[random.Next(source.Count)];
        candidates.Remove(choice);
        return choice;
    }
}

/// <summary>產生戰鬥獎勵的技能選項。只做計算，不碰場景也不碰 UI。</summary>
public static class SkillRewardGenerator
{
    /// <summary>從關卡指定的技能裡，挑出玩家還沒擁有的</summary>
    public static List<SkillDefinition> FilterUnowned(IReadOnlyList<SkillDefinition> skills, PlayerSkillPool pool)
    {
        List<SkillDefinition> result = new List<SkillDefinition>();
        for (int i = 0; skills != null && i < skills.Count; i++)
        {
            if (skills[i] != null && !pool.Contains(skills[i].skillId) && !result.Contains(skills[i]))
                result.Add(skills[i]);
        }

        return result;
    }

    /// <summary>可以拿來抽的技能：還沒擁有、有流派、而且不在 exclude 裡</summary>
    public static List<SkillDefinition> Candidates(
        IReadOnlyList<SkillDefinition> library, PlayerSkillPool pool, ICollection<SkillDefinition> exclude = null)
    {
        List<SkillDefinition> candidates = FilterUnowned(library, pool);
        candidates.RemoveAll(skill => skill.archetype == SkillArchetype.None || (exclude != null && exclude.Contains(skill)));
        return candidates;
    }

    public static List<SkillDefinition> Generate(
        IReadOnlyList<SkillDefinition> library, PlayerSkillPool pool,
        SkillArchetype leaning, float leanChance, int count, System.Random random,
        ICollection<SkillDefinition> exclude = null)
    {
        List<SkillDefinition> candidates = Candidates(library, pool, exclude);

        List<SkillDefinition> offers = new List<SkillDefinition>(count);
        while (offers.Count < count && candidates.Count > 0)
            offers.Add(LeaningSkillPicker.Take(candidates, leaning, leanChance, random));

        return offers;
    }
}
