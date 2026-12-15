using System.Collections.Generic;

/// <summary>
/// 產生戰鬥獎勵的技能選項。每一格先用 leanChance 的機率「指定從玩家傾向的流派抽」，
/// 沒中就從所有還沒擁有的技能裡平均抽，所以其他流派永遠有機會出現。
/// 只做計算，不碰場景也不碰 UI。
/// </summary>
public static class SkillRewardGenerator
{
    public static List<SkillDefinition> Generate(
        IReadOnlyList<SkillDefinition> library, PlayerSkillPool pool,
        SkillArchetype leaning, float leanChance, int count, System.Random random)
    {
        List<SkillDefinition> candidates = new List<SkillDefinition>();
        for (int i = 0; library != null && i < library.Count; i++)
        {
            SkillDefinition skill = library[i];
            if (skill != null && skill.archetype != SkillArchetype.None && !pool.Contains(skill.skillId))
                candidates.Add(skill);
        }

        List<SkillDefinition> offers = new List<SkillDefinition>(count);
        List<SkillDefinition> leaningCandidates = new List<SkillDefinition>();

        while (offers.Count < count && candidates.Count > 0)
        {
            List<SkillDefinition> source = candidates;
            if (leaning != SkillArchetype.None && random.NextDouble() < leanChance)
            {
                leaningCandidates.Clear();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if ((candidates[i].archetype & leaning) != 0)
                        leaningCandidates.Add(candidates[i]);
                }

                if (leaningCandidates.Count > 0)
                    source = leaningCandidates;
            }

            SkillDefinition choice = source[random.Next(source.Count)];
            offers.Add(choice);
            candidates.Remove(choice);
        }

        return offers;
    }
}
